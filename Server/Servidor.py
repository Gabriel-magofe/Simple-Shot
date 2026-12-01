import os
import sys
import socket
import secrets
import threading
import time
from mysql.connector import Error
PATH = os.path.dirname(os.path.abspath(__file__))
sys.path.append(os.path.dirname(PATH))
from Banco import Banco

HOST = '0.0.0.0'
PORT_UDP = 5005
PORT_TCP = 5006
s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
s.bind((HOST, PORT_UDP))
print(f"Rodando na porta {PORT_UDP}...")  

itens = [False] * 9
gamers = {}
tokens_ativos = {}
tokens_pendentes = {}
tokens_lock = threading.Lock()
ids_ativos = {}
LIMITE= 44
partida_iniciada = False
VALIDADE_TOKEN = 120

def limpar_tokens_expirados():
    agora = time.monotonic()
    expirados = [
        token for token, dados in tokens_pendentes.items()
        if dados[2] <= agora
    ]
    for token in expirados:
        del tokens_pendentes[token]

def alocar_id():
    ids_em_uso = set(ids_ativos.values())
    ids_em_uso.update(dados[1] for dados in tokens_pendentes.values())
    for jogador_id in range(1, LIMITE + 1):
        if jogador_id not in ids_em_uso:
            return jogador_id
    return None

def verify_new_player(addr_cli, token):
    with tokens_lock:
        if addr_cli in tokens_ativos:
            status = 200 if tokens_ativos[addr_cli] == token else 401
            s.sendto(str(status).encode('utf-8'), addr_cli)
            return status
        if partida_iniciada:
            s.sendto(b"403", addr_cli)
            return 403
        if len(gamers) >= LIMITE:
            s.sendto(b"503", addr_cli)
            return 503
        id_texto, separador, segredo = token.partition(":")
        try:
            jogador_id = int(id_texto)
        except ValueError:
            s.sendto(b"401", addr_cli)
            return 401
        limpar_tokens_expirados()
        dados = tokens_pendentes.get(segredo) if separador else None
        if dados is None or dados[1] != jogador_id:
            s.sendto(b"401", addr_cli)
            return 401

        del tokens_pendentes[segredo]
        gamers[addr_cli] = dados[0]
        tokens_ativos[addr_cli] = token
        ids_ativos[addr_cli] = jogador_id
    s.sendto(b"200", addr_cli)
    print(f"Conexão aceita de {addr_cli} com jogador {dados[0]} (ID {jogador_id}).")
    return 200

def player_out(addr_cli, token):
    with tokens_lock:
        if addr_cli not in gamers:
            status = 404
        elif tokens_ativos.get(addr_cli) != token:
            status = 401
        else:
            print(f"Jogador {gamers[addr_cli]} desconectado.")
            del gamers[addr_cli]
            del tokens_ativos[addr_cli]
            del ids_ativos[addr_cli]
            status = 200
    s.sendto(str(status).encode('utf-8'), addr_cli)
    return status

def iniciar_partida():
    global partida_iniciada
    with tokens_lock:
        if partida_iniciada:
            print("A partida já foi iniciada.")
            return
        if not gamers:
            print("Não há jogadores conectados.")
            return
        partida_iniciada = True
        jogadores = list(gamers)
    for endereco in jogadores:
        s.sendto(b"START", endereco)
    print("Partida iniciada.")

def comandos_servidor():
    while True:
        try:
            comando = input("start para iniciar a partida: ").strip().lower()
        except EOFError:
            return
        if comando == "start":
            iniciar_partida()
        elif comando:
            print("Comando desconhecido")

def servidor_login():
    s_tcp = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    s_tcp.bind((HOST, PORT_TCP))
    s_tcp.listen(5)
    print(f"Login rodando na porta {PORT_TCP}...")
    while True:
        conn, addr = s_tcp.accept()
        print(f"Conexão de login recebida de {addr}")
        with conn:
            data = conn.recv(1024).decode('utf-8').strip()
            comando, separador, credenciais = data.partition(":")
            nome, separador_nome, senha = credenciais.partition(":")
            credenciais_validas = (
                separador
                and separador_nome
                and nome
                and senha
                and len(nome) <= 20
                and ":" not in nome
                and len(senha.encode('utf-8')) <= 72
            )
            if comando not in ("LOGIN", "REGISTER") or not credenciais_validas:
                resposta = "REGISTER_INVALIDO" if comando == "REGISTER" else "LOGIN_INVALIDO"
                conn.sendall(resposta.encode('utf-8'))
                continue
            if comando == "LOGIN":
                with tokens_lock:
                    if partida_iniciada:
                        conn.sendall(b"LOGIN_FECHADO")
                        continue
            try:
                if comando == "REGISTER":
                    if Banco.buscar_usuario(nome):
                        conn.sendall(b"REGISTER_EXISTE")
                    elif Banco.cadastrar_usuario(nome, senha):
                        conn.sendall(b"REGISTER_OK")
                    else:
                        conn.sendall(b"REGISTER_ERRO")
                    continue

                login_valido = Banco.verificar_login(nome, senha)
            except Error as e:
                print(f"Erro ao verificar login: {e}")
                conn.sendall(b"REGISTER_ERRO" if comando == "REGISTER" else b"LOGIN_ERRO")
                continue
            if not login_valido:
                conn.sendall(b"LOGIN_NEGADO")
                continue
            with tokens_lock:
                if partida_iniciada:
                    conn.sendall(b"LOGIN_FECHADO")
                    continue
                limpar_tokens_expirados()
                jogador_id = alocar_id()
                if jogador_id is None:
                    conn.sendall(b"LOGIN_CHEIO")
                    continue
                token = secrets.token_urlsafe(24)
                tokens_pendentes[token] = (
                    nome,
                    jogador_id,
                    time.monotonic() + VALIDADE_TOKEN
                )
            conn.sendall(f"LOGIN_OK:{token}|{jogador_id}".encode('utf-8'))
thread_login = threading.Thread(target=servidor_login, daemon=True)
thread_login.start()
thread_comandos = threading.Thread(target=comandos_servidor, daemon=True)
thread_comandos.start()


while True: 
    try:
        
        dados, addr_cli = s.recvfrom(1024)
        d_traduzido = dados.decode('utf-8')
        
        if d_traduzido.startswith("CONNECT:"):
            verify_new_player(addr_cli, d_traduzido.removeprefix("CONNECT:"))
            continue
        if d_traduzido.startswith("DISCONNECT:"):
            player_out(addr_cli, d_traduzido.removeprefix("DISCONNECT:"))
            continue

        tipo, separador, conteudo = d_traduzido.partition(":")
        with tokens_lock:
            nome = gamers.get(addr_cli)
            conectado = nome is not None
            ativa = partida_iniciada
            jogadores = list(gamers)

        if not conectado:
            s.sendto(b"401", addr_cli)
            continue

        if tipo.startswith("I") and tipo[1:].isdigit():
            numero_item = int(tipo[1:])
            if not separador or not 1 <= numero_item <= len(itens) or conteudo.lower() != "true":
                s.sendto(b"400", addr_cli)
                continue
            if not ativa:
                s.sendto(b"403", addr_cli)
                continue
            with tokens_lock:
                itens[numero_item - 1] = True
                jogadores = list(gamers)
            mensagem = f"I{numero_item}:true".encode('utf-8')
            for endereco in jogadores:
                s.sendto(mensagem, endereco)
            continue

        if tipo not in ("STATE", "SHOT", "HIT", "KILL") or not separador:
            s.sendto(b"400", addr_cli)
            continue
        if not ativa:
            s.sendto(b"403", addr_cli)
            continue

        mensagem = f"{tipo}:{nome}:{conteudo}".encode('utf-8')
        for endereco in jogadores:
            if endereco != addr_cli:
                s.sendto(mensagem, endereco)
    except KeyboardInterrupt:
        print("\nDesligando...")
        break

s.close()