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
participantes_partida = set()
jogadores_mortos = set()
jogadores_finalizados = set()
abates_partida = {}
pontuação = {}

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

def enviar_resumo(addr_cli, resultado):
    with tokens_lock:
        nome = gamers.get(addr_cli)
        abates = abates_partida.get(addr_cli, 0)
    if nome is None:
        return

    jogador = Banco.buscar_usuario(nome)
    if jogador is None:
        s.sendto(b"RESUMO_ERRO", addr_cli)
        return

    mensagem = (
        f"RESULT:{resultado}|{abates}|{jogador[3]}|"
        f"{jogador[4]}|{jogador[5]}"
    )
    s.sendto(mensagem.encode("utf-8"), addr_cli)

def notificar_jogadores_vivos():
    with tokens_lock:
        quantidade_jogadores = sum(
            1 for endereco in participantes_partida
            if endereco in gamers and endereco not in jogadores_mortos
        )
        clientes_partida = list(gamers)
    mensagem_jogadores = f"PLAYERS:{quantidade_jogadores}".encode("utf-8")
    for endereco in clientes_partida:
        s.sendto(mensagem_jogadores, endereco)

def registrar_morte(addr_cli, id_atacante=None):
    with tokens_lock:
        if (
            addr_cli not in participantes_partida
            or addr_cli in jogadores_mortos
            or addr_cli in jogadores_finalizados
        ):
            return False

        nome_morto = gamers.get(addr_cli)
        atacante = None
        if id_atacante is not None:
            atacante = next(
                (endereco for endereco, jogador_id in ids_ativos.items()
                 if jogador_id == id_atacante),
                None
            )
            if (
                atacante is None
                or atacante == addr_cli
                or atacante in jogadores_mortos
                or atacante not in participantes_partida
            ):
                return False
            abates_partida[atacante] += 1

        jogadores_mortos.add(addr_cli)
        jogadores_finalizados.add(addr_cli)
        pontuacao_eliminacao = len(jogadores_mortos)
        pontuação[addr_cli] = pontuacao_eliminacao
        sobreviventes = participantes_partida - jogadores_mortos - jogadores_finalizados
        vencedor = (
            next(iter(sobreviventes))
            if len(participantes_partida) > 1 and len(sobreviventes) == 1
            else None
        )
        if vencedor is not None:
            jogadores_finalizados.add(vencedor)
        nome_atacante = gamers.get(atacante) if atacante is not None else None
        nome_vencedor = gamers.get(vencedor) if vencedor is not None else None
        pontos_vencedor = sum(pontuação.values()) + 10 if vencedor is not None else 0

    if nome_atacante is not None:
        Banco.registrar_kill(nome_atacante)
    if nome_morto is not None:
        Banco.registrar_derrota(nome_morto)
        Banco.adicionar_pontos(nome_morto, pontuacao_eliminacao)
        enviar_resumo(addr_cli, "DERROTA")
    if vencedor is not None and nome_vencedor is not None:
        Banco.registrar_vitoria(nome_vencedor)
        Banco.adicionar_pontos(nome_vencedor, pontos_vencedor)
        enviar_resumo(vencedor, "VITORIA")
    notificar_jogadores_vivos()
    return True

def liberar_nova_partida():
    global partida_iniciada, participantes_partida
    global jogadores_mortos, jogadores_finalizados, abates_partida
    with tokens_lock:
        if (
            not partida_iniciada
            or not participantes_partida
            or not participantes_partida.issubset(jogadores_finalizados)
        ):
            return False

        partida_iniciada = False
        participantes_partida = set()
        jogadores_mortos = set()
        jogadores_finalizados = set()
        abates_partida = {}
        itens[:] = [False] * len(itens)

    print("Partida encerrada. Digite 'start' para iniciar outra.")
    return True

def player_out(addr_cli, token):
    registrar_derrota = False
    with tokens_lock:
        if addr_cli not in gamers:
            status = 404
        elif tokens_ativos.get(addr_cli) != token:
            status = 401
        else:
            status = 200
            registrar_derrota = (
                addr_cli in participantes_partida
                and addr_cli not in jogadores_finalizados
            )
    if status == 200 and registrar_derrota:
        registrar_morte(addr_cli)
    if status == 200:
        with tokens_lock:
            if addr_cli in gamers:
                print(f"Jogador {gamers[addr_cli]} desconectado.")
                del gamers[addr_cli]
                del tokens_ativos[addr_cli]
                del ids_ativos[addr_cli]
    s.sendto(str(status).encode('utf-8'), addr_cli)
    if status == 200 and registrar_derrota:
        liberar_nova_partida()
    notificar_jogadores_vivos()
    return status

def iniciar_partida():
    global partida_iniciada, participantes_partida, jogadores_mortos
    global jogadores_finalizados, abates_partida
    with tokens_lock:
        if partida_iniciada:
            print("A partida já foi iniciada.")
            return
        if not gamers:
            print("Não há jogadores conectados.")
            return
        partida_iniciada = True
        jogadores = list(gamers)
        participantes_partida = set(jogadores)
        jogadores_mortos = set()
        jogadores_finalizados = set()
        abates_partida = {endereco: 0 for endereco in jogadores}
        pontuação.clear()
    for endereco in jogadores:
        s.sendto(b"START", endereco)
    notificar_jogadores_vivos()
    print("Partida iniciada.")

def comandos_servidor():
    while True:
        try:
            comando = input("start para iniciar a partida e exit para desligar: ").strip().lower()
        except EOFError:
            return
        if comando == "start":
            iniciar_partida()
        if comando == "exit":
            print("Desligando servidor...")
            os._exit(0)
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

        if tipo not in ("STATE", "SHOT", "HIT", "KILL", "DEATH") or not separador:
            s.sendto(b"400", addr_cli)
            continue
        if not ativa:
            s.sendto(b"403", addr_cli)
            continue

        if tipo == "DEATH":
            try:
                id_morto = int(conteudo)
            except ValueError:
                s.sendto(b"400", addr_cli)
                continue
            with tokens_lock:
                remetente_id = ids_ativos.get(addr_cli)
            if id_morto != remetente_id:
                s.sendto(b"400", addr_cli)
                continue
            if registrar_morte(addr_cli):
                mensagem = f"DEATH:{nome}:{id_morto}".encode("utf-8")
                for endereco in jogadores:
                    if endereco != addr_cli:
                        s.sendto(mensagem, endereco)
                liberar_nova_partida()
            continue

        if tipo == "KILL":
            partes_abate = conteudo.split("|")
            if len(partes_abate) != 2:
                s.sendto(b"400", addr_cli)
                continue
            try:
                id_atacante, id_morto = map(int, partes_abate)
            except ValueError:
                s.sendto(b"400", addr_cli)
                continue
            with tokens_lock:
                remetente_id = ids_ativos.get(addr_cli)
                atacante_conectado = id_atacante in ids_ativos.values()
            if (
                id_morto != remetente_id
                or id_atacante == id_morto
                or not atacante_conectado
            ):
                s.sendto(b"400", addr_cli)
                continue
            if registrar_morte(addr_cli, id_atacante):
                mensagem = f"KILL:{nome}:{conteudo}".encode("utf-8")
                for endereco in jogadores:
                    if endereco != addr_cli:
                        s.sendto(mensagem, endereco)
                liberar_nova_partida()
            continue

        mensagem = f"{tipo}:{nome}:{conteudo}".encode('utf-8')
        for endereco in jogadores:
            if endereco != addr_cli:
                s.sendto(mensagem, endereco)
        
    except KeyboardInterrupt:
        print("\nDesligando...")
        break

s.close()