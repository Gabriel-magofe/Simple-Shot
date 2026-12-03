using System.Net.Sockets;
using System.Net;
using System.Numerics;
using System.Text;
using System.Globalization;
using System.Security.Cryptography;
using Raylib_cs;
using Color = Raylib_cs.Color;

public enum Direcao
{
    Frente,
    FrenteD,
    Direita,
    TrasD,
    Tras,
    TrasE,
    Esquerda,
    FrenteE
}
public enum Tipo
{
    Tiro,
    HP,
    Shield
    
}

class RedeUDP
{
    public UdpClient UDP = new();
    public IPEndPoint servidor;
    public bool conectado = false;

    public RedeUDP(string ip, int porta = 5005)
    {
        servidor = new IPEndPoint(IPAddress.Parse(ip), porta);
        UDP.Client.Blocking = false;
    }

    public void Enviar(string msg)
    {
        byte[] dados = Encoding.UTF8.GetBytes(msg);
        UDP.Send(dados, dados.Length, servidor);
    }

    public List<string> ReceberTodos()
    {
        List<string> mensagens = [];
        while (UDP.Available > 0)
        {
            try
            {
                IPEndPoint remoto = new(IPAddress.Any, 0);
                byte[] dados = UDP.Receive(ref remoto);
                mensagens.Add(Encoding.UTF8.GetString(dados));
            }
            catch { break; }
        }
        return mensagens;
    }
}

class Cubo(Vector3 a, Vector3 b, int tipo=1)
{
    public int tipo = tipo;
    public Vector3 onde = a;
    public Vector3 tamanho 
    { 
        get; 
        private set
        {
            if (value.X >= 0 && value.Y >= 0 && value.Z >= 0) field = value;
        }
    } = b;
    public virtual BoundingBox[] hitbox => [new(onde - (tamanho /2), onde + (tamanho / 2))];


    public virtual void aparecer()
    {
        Raylib.DrawCubeV
        (
            onde, 
            tamanho, 
            tipo==1?Color.Gray:tipo==2?new(105,100,83,255):tipo==3?new(170,170,170,255):new(39,41,48,225)
        );
        Raylib.DrawCubeWiresV(onde, tamanho, Color.Black);
    }
    public static float Distancia(BoundingBox a, BoundingBox b)
    {
        float dx = MathF.Max(0.0f, MathF.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X));
        float dz = MathF.Max(0.0f, MathF.Max(a.Min.Z - b.Max.Z, b.Min.Z - a.Max.Z));

        
        return MathF.Sqrt(dx * dx + dz * dz);
    }
    // public static float DistanciaY(BoundingBox a, BoundingBox b)
    // {
    //     float dy = MathF.Max(0.0f, MathF.Max(a.Min.Y - b.Max.Y, b.Min.Y - a.Max.Y));
        
    //     return MathF.Sqrt(dy * dy);
    // }
    
}
class Item(Vector3 pos,Tipo tipo)
{
    public float raio = 0.75f;
    public bool coletado = false;
    public Vector3 onde = pos;
    public Tipo a = tipo;
    public BoundingBox hitbox => new(onde - (new Vector3(0.5f,0.5f,0.5f) /2), onde + (new Vector3(0.5f,0.5f,0.5f) / 2));
    public void aparecer()
    {
        Raylib.DrawSphere(onde,raio, a == Tipo.Tiro? Color.Orange:a == Tipo.Shield?new Color(150,210,230,255):Color.Lime);
        Raylib.DrawSphereWires(onde,raio,16,6,a == Tipo.Tiro? Color.Red:a == Tipo.Shield?Color.Blue:Color.DarkGreen);
    }
}
class Player : Cubo
{
    public override BoundingBox[] hitbox => [new(onde - (tamanho /2), onde + (tamanho / 2)), new(new Vector3(onde.X,onde.Y+0.07f,onde.Z) - (tamanho /2), onde + (tamanho / 2)),new(new Vector3(onde.X,onde.Y-0.075f,onde.Z) - (tamanho /2), onde + (tamanho / 2))];
    public Direcao olhando = Direcao.Frente;
    Vector3 frente => olhando switch
    {
        Direcao.Frente => new(0f, 0f, -1f),
        Direcao.FrenteD => Vector3.Normalize(new(1f, 0f, -1f)),
        Direcao.Direita => new(1f, 0f, 0f),
        Direcao.TrasD => Vector3.Normalize(new(1f, 0f, 1f)),
        Direcao.Tras => new(0f, 0f, 1f),
        Direcao.TrasE => Vector3.Normalize(new(-1f, 0f, 1f)),
        Direcao.Esquerda => new(-1f, 0f, 0f),
        Direcao.FrenteE => Vector3.Normalize(new(-1f, 0f, -1f)),
        _ => new(0f, 0f, -1f)
    };
    public (bool, float) mini_imuni = (false, 0);
    public float time_mort = 0f;
    Vector3 direita => new(-frente.Z, 0f, frente.X);
   public int arm = 1;
    public Vector3 cord_de_ini;
    public Vector3 cord_de_fim;

    public bool ini;
    public int id;
    public bool conectado = false;
    public bool atirando = false;
    public bool acertooou = false;
    public float time_tiro = 0;
    public float munição = 3;
    public float golpear = 1;
    public bool act_shield = false;
    public float shield = 3;
    public float max_shield = 3;
    public int vida;
    public bool pulando = false;
    public bool saut_carregando = false;
    public float queda=0f;
    public bool pisando = false;
    public float saut_carga = 45f;
    public float vel = 10f;
    public bool acl = false;
    
    public Player(Vector3 pos,int v,bool inimigo = true, Vector3? size = null) : base(pos, size ?? new Vector3(1.2f, 2.5f, 1.2f))
    {
        vida = v;
        ini = inimigo;
    }
    public void Pulo(float dt)
    {
        onde.Y += saut_carga*dt;
    }
    public void cair(float dt)
    {
        if (pisando && !pulando) {queda=0f;return;}
        queda += 190f*dt;
        // if (queda > 12f*dt) queda = 12f*dt; 
        onde.Y -= queda*dt;
        if (onde.Y < -2f) {queda=0;onde.Y=10f;}
    }
    public void pisar(List<Cubo> a)
    {
        pisando = false;
        foreach (var i in a)
        {
            if (Distancia(hitbox[0], i.hitbox[0]) > 0f) continue;
            
            if (Raylib.CheckCollisionBoxes(hitbox[2],i.hitbox[0]))
            {
                if (onde.Y  > i.onde.Y)
                {
                    if (!pulando) onde.Y = i.hitbox[0].Max.Y + (tamanho.Y / 2.0f);
                    queda = 0f;
                    pulando = false;
                    pisando=true;
                    if (!saut_carregando) saut_carga =45f;
                }
                
            }
        }

    }
    public void aiMinhaCabeca(List<Cubo> a)
    {
        
        if (!pulando || (saut_carga <= queda)) return;

        foreach (var i in a)
        {
            if (Distancia(hitbox[0], i.hitbox[0]) > 8f) continue;

            if (Raylib.CheckCollisionBoxes(hitbox[0], i.hitbox[0]))
            {
                
                if (onde.Y < i.onde.Y)
                {
                    onde.Y = i.hitbox[0].Min.Y - (tamanho.Y / 2.0f);
                    pulando = false;
                    saut_carga = 45f;
                }
            }
        }
    }
    public void colectItem(List<Item> a, RedeUDP rede)
    {
        int index = 0;
        foreach(var i in a)
        {
            index++;
            if(Distancia(hitbox[0],i.hitbox) > 15 || i.coletado) continue;
            if(Raylib.CheckCollisionBoxSphere(hitbox[0],i.onde,i.raio))
            {
                i.coletado = true;
                if (rede.conectado) rede.Enviar($"I{index}:true");


                if (i.a == Tipo.Tiro) munição += 12;
                else if(i.a == Tipo.HP) {vida += 2;if (vida>5) vida = 5;}
                else {act_shield=false;shield = 45; max_shield = 45f;}
            }
        }
    }
    public void mover(float dt, int dir, List<Cubo> a)
    {

        Vector3 direcao = dir switch
        {
            0 => frente,
            1 => -frente,
            2 => -direita,
            3 => direita,
            _ => Vector3.Zero
        };

        float X_antes = onde.X;
        float Z_antes = onde.Z;

        onde += direcao * vel * dt;

        onde.X = Math.Clamp(onde.X, -319f, 319f);
        foreach (var i in a)
        {
            if (Distancia(hitbox[0], i.hitbox[0]) > 8f || i.tamanho.Y < 1.25f) continue;

            if (Raylib.CheckCollisionBoxes(hitbox[1], i.hitbox[0]))
            {
                onde.X = X_antes;
            }
        }
        onde.Z = Math.Clamp(onde.Z, -319f, 319f);
        foreach (var i in a)
        {
            if (Distancia(hitbox[0], i.hitbox[0]) > 8f || i.tamanho.Y < 1.25f) continue;

            if (Raylib.CheckCollisionBoxes(hitbox[1], i.hitbox[0]))
            {
                onde.Z = Z_antes;
            }
        }
    }   
    public void ataque(List<Cubo> a)
    {
        if (arm == 1)
        {

            cord_de_ini = onde + (direita * 0.9f) + (frente * 0.8f);

            float alc = 32.0f;
            cord_de_fim = cord_de_ini + (frente * alc);

            Ray ray = new(cord_de_ini, frente);

            foreach (var i in a)
            {
                if (Distancia(hitbox[0], i.hitbox[0]) > 32f) continue;

                RayCollision colisao = Raylib.GetRayCollisionBox(ray, i.hitbox[0]);

                if (colisao.Hit && colisao.Distance < alc)
                {
                    alc = colisao.Distance;
                    cord_de_fim = colisao.Point;
                }
            }
        }
    }
    public void takeDano(Dictionary<int,Player> a ,float dt , RedeUDP rede)
    {
        if (mini_imuni.Item1)
        {
            mini_imuni.Item2 += dt;
            if (mini_imuni.Item2 >= 0.2) {mini_imuni.Item2 = 0;mini_imuni.Item1=false;}
            return;
        }
        foreach(var i in a.Values)
        {
            if (i.acertooou) continue;
            if (i.atirando)
            {
                if (Distancia(hitbox[0],new BoundingBox(i.cord_de_ini,i.cord_de_ini)) > 35 || Distancia(hitbox[0],new BoundingBox(i.cord_de_fim,i.cord_de_fim)) > 35 || !i.conectado) continue;
                
                Vector3 diferenca = i.cord_de_fim - i.cord_de_ini;
                float comp_linha = diferenca.Length();
                Vector3 direcao = Vector3.Normalize(diferenca);

                Ray linhaRay = new Ray(i.cord_de_ini, direcao);

                RayCollision colisao = Raylib.GetRayCollisionBox(linhaRay, hitbox[0]);

                if (colisao.Hit && colisao.Distance <= comp_linha)
                {
                    if (!act_shield && !mini_imuni.Item1)
                    {
                        vida -=1;
                        mini_imuni = (true,0);
                        i.acertooou = true;
                        if (vida > 0)
                        {
                            rede.Enviar($"HIT:{i.id}|{id}");
                        }
                        else
                        {
                            rede.Enviar($"KILL:{i.id}|{id}");
                            SimpleShot.pos_partida = SimpleShot.vivos;
                        }
                    }
                }
            }
        }
    }
    public override void aparecer()
    {
        float radius = MathF.Sqrt(tamanho.X / 2.0f * (tamanho.X / 2.0f) + tamanho.Z / 2.0f * (tamanho.Z / 2.0f));

        Vector3 start = new Vector3(onde.X, onde.Y - (tamanho.Y / 2.0f), onde.Z);
        Vector3 end = new Vector3(onde.X, onde.Y + (tamanho.Y / 2.0f), onde.Z);

        
        if (arm == 1)
        {
            float angulo = olhando switch
            {
                Direcao.Frente => 0f,
                Direcao.FrenteD => 315f,
                Direcao.Direita => 270f,
                Direcao.TrasD => 225f,
                Direcao.Tras => 180f,
                Direcao.TrasE => 135f,
                Direcao.Esquerda => 90f,
                Direcao.FrenteE => 45f,
                _ => 0f
            };

            Rlgl.PushMatrix();

            Rlgl.Translatef(onde.X, onde.Y, onde.Z);

            Rlgl.Rotatef(angulo, 0.0f, 1.0f, 0.0f);

            Raylib.DrawCubeV(new Vector3(0.9f, 0f, -0.8f),new Vector3(0.3f, 0.3f, 1.8f), Color.Black);
            Raylib.DrawCubeWiresV(new Vector3(0.9f, 0f, -0.8f), new Vector3(0.3f, 0.3f, 1.8f), Color.DarkGray);

            Rlgl.PopMatrix();
        }
        if (!ini)
        {
            if (act_shield)
            {
                Raylib.DrawCapsule(start,end,radius,16,8, new Color(150,210,230,120));
                Raylib.DrawCapsuleWires(start,end,radius,8,8,Color.DarkBlue);
            }
            else
            {
                Raylib.DrawCapsule(start,end,radius,16,8, mini_imuni.Item1?new Color(255,127,39,120):new Color(190,190,190,120));
                Raylib.DrawCapsuleWires(start,end,radius,8,8,mini_imuni.Item1?Color.Red:Color.DarkGray);
            }           
        } else
        {
            if (vida <= 0)
            {
                float progresso = Math.Clamp(time_mort / 1.0f, 0f, 1f);
                byte tom = (byte)(190 * (1f - progresso));
                Raylib.DrawCapsule(start, end, radius, 16, 8, new Color(tom, tom, tom, (byte)255));
                Raylib.DrawCapsuleWires(start, end, radius, 8, 8, Color.Black);
            }
            else if (mini_imuni.Item2 > 0f)
            {
                Raylib.DrawCapsule(start, end, radius, 16, 8, new Color(237, 28, 36, 255));
                Raylib.DrawCapsuleWires(start, end, radius, 8, 8, Color.Maroon);
            }
            else if (act_shield)
            {
                Raylib.DrawCapsule(start,end,radius,16,8, new Color(150,210,230,255));
                Raylib.DrawCapsuleWires(start,end,radius,8,8,Color.DarkBlue);
            }
            else
            {
                Raylib.DrawCapsule(start,end,radius,16,8, new Color(190,190,190,255));
                Raylib.DrawCapsuleWires(start,end,radius,8,8,Color.DarkGray);
            }    
        }
        
        
    }
}
class TextBox(Vector2 pos)
{
    public Rectangle area = new(pos.X, pos.Y, 350, 50);
    public string text = "";
    int frame = 0;
    public bool apertado = false;
    public bool visivel = true;
    public void Aparecer()
    {
        Raylib.DrawRectangleRec(area,Color.LightGray);
        Raylib.DrawRectangleLinesEx(area, 3, apertado? Color.Red : Color.DarkGray);

        int font_size = (int)(50 * 0.5f);

        while (Raylib.MeasureText(text, font_size) > 350 - 20 && font_size > 10)
        {
            font_size--;
        }

        int textX = (int)(area.X + (area.Width - Raylib.MeasureText(text, font_size)) / 2f);
        int textY = (int)(area.Y + (area.Height - font_size) / 2f);

        string x = "";
        for (var i = 0; i<text.Length;i++)
        {
            x += '*';
        }

        if (visivel) Raylib.DrawText(text, textX, textY, font_size, Color.Black);
        else Raylib.DrawText(x, textX, textY, font_size, Color.Black);

        
        if (apertado && (text.Length < 20) && (frame / 20 % 2 == 0))
        {
            if (visivel) Raylib.DrawText("_", textX + Raylib.MeasureText(text, font_size) + 2, textY, font_size, Color.Maroon);
            else  Raylib.DrawText("_", textX + Raylib.MeasureText(x, font_size) + 2, textY, font_size, Color.Maroon);
        }

    }
    public void Receba()
    {
        if (apertado)
        {
            Raylib.SetMouseCursor(MouseCursor.IBeam);

            int key = Raylib.GetCharPressed();

            while (key > 0)
            {
                if ((key >= 32) && (key <= 125) && (text.Length < 20))
                {
                    text += (char)key;
                }
                key = Raylib.GetCharPressed();
            }

            if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && text.Length > 0)
            {
                text = text.Substring(0, text.Length - 1);
            }

            frame++;
        }
        else
        {
            Raylib.SetMouseCursor(MouseCursor.Default);
            frame = 0;
        }
    }
}
public record struct Botao(Vector2 pos, Vector2 size, Color cor, string text)
{
    public Color textC = Color.Black;
    public Rectangle rec = new(pos.X,pos.Y,size.X,size.Y);
    public void Desenhar()
    {
        Raylib.DrawRectangleV(pos, size, cor);
        Raylib.DrawRectangleLinesEx(new(pos.X,pos.Y,size.X,size.Y),3f,Color.Black);

        int font_size = (int)(size.Y * 0.5f);

        while (Raylib.MeasureText(text, font_size) > size.X - 20 && font_size > 10)
        {
            font_size--;
        }

        int textX = (int)(pos.X + (size.X - Raylib.MeasureText(text, font_size)) / 2f);
        int textY = (int)(pos.Y + (size.Y - font_size) / 2f);

        Raylib.DrawText(text, textX, textY, font_size, textC);
    }
}

class SimpleShot
{
    static Player jojo = new(new(0f, 1f, 0f), 3,false);

    static TextBox T = new(new(260,200));
    static TextBox S = new(new(260,280));

    static bool teste = false;
    static public bool login = false;
    static bool create = false;
    static bool logado = false;
    static string text="";
    static string token = "";

    static bool em_partida = false;
    static bool aguardando = false;
    static bool sala = false;

    static int dano = 0;
    static int p_kill = 0;
    public static int pos_partida = 0;
    public static int vivos = 3;
    static string result = "";
    static string pontos_totais = "0";
    static string vitorias = "0";

    static string ip = "10.125.231.193";
    static int porta = 5006;
    static RedeUDP rede = new(ip, 5005);

    static void Main()
    {

        Raylib.InitWindow(900, 750, "SimpleShot");
        Raylib.InitAudioDevice();

        Camera3D camera = new()
        {
            Up = new Vector3(0.0f, 1.0f, 0.0f),
            // Position = jojo.onde + new Vector3(0f, 16f, 10f),
            Target = new Vector3(0.0f, 0.0f, 0.0f),
            Projection = CameraProjection.Perspective,
            FovY = 50.0f
        };

        Vector3 camera_offset;
        Vector3 jo_offset;

        Music menu = Raylib.LoadMusicStream("Musica/Sans.mp3");
        Raylib.SetMusicVolume(menu, 1f);
        Music derrota = Raylib.LoadMusicStream("Musica/meme-final-credit.mp3");
        Music vict = Raylib.LoadMusicStream("Musica/Giorno_s Theme_ but only the best part(MP3_160K).mp3");
        Music partM =  Raylib.LoadMusicStream("Musica/Michael-Jackson-Bad-_Shortened-Version_.ogg");
        // Music partM = menu;
        Music v2 =  Raylib.LoadMusicStream("Musica/ASGORE.ogg");
        // Music v2 = vict;
        // Music derrota = Raylib.
        Music music_act = menu;
        
        Cubo chao = new(new(0.0f, 0.0f, 0.0f),new(640.0f, 0.2f, 640.0f),1);

        List<Cubo> plat = [
            chao, 
            //centro\torre
            new(new(4f, 7f, 4f),new(7.0f, 1.8f, 7.0f),3),
            new(new(-4f, 14f, 4f),new(7.0f, 1.8f, 7.0f),3),
            new(new(-4f, 21f, -4f),new(7.0f, 1.8f, 7.0f),3),
            new(new(4f, 28f, -4f),new(7.0f, 1.8f, 7.0f),3),
            new(new(4f, 35f, 4f),new(7.0f, 1.8f, 7.0f),3),
            new(new(-4f, 42f, 4f),new(7.0f, 1.8f, 7.0f),3),
            
            new(new(33.5f, 46f, 0f),  new(53f, 1.8f, 120.0f)),
            new(new(-33.5f, 46f, 0f), new(53f, 1.8f, 120.0f)),
            new(new(0f, 46f, 33.5f),  new(14f, 1.8f, 53.0f)),
            new(new(0f, 46f, -33.5f), new(14f, 1.8f, 53.0f)),

            new(new(60.5f, 49.9f, 0f), new(1f, 6f, 122f), 2),
            new(new(-60.5f, 49.9f, 0f), new(1f, 6f, 122f), 2),
            new(new(0f, 49.9f, 60.5f), new(122f, 6f, 1f), 2),
            new(new(0f, 49.9f, -60.5f), new(122f, 6f, 1f), 2),

            new(new(-68.0f, 58.7f, 68.0f),new(2.3f, 5.2f, 2.3f),3),
            new(new(-68.0f, 56f, 68.0f),new(7.0f, 1.8f, 7.0f),3),

            new(new(45f, 48.4f, 27.5f), new(1f, 3.5f, 65f), 2),
            new(new(30f, 48.4f, -27.5f), new(1f, 3.5f, 65f), 2),
            new(new(15f, 48.4f, 27.5f), new(1f, 3.5f, 65f), 2),
            new(new(-15f, 48.4f, -27.5f), new(1f, 3.5f, 65f), 2),
            new(new(-30f, 48.4f, 27.5f), new(1f, 3.5f, 65f), 2),
            new(new(-45f, 48.4f, -27.5f), new(1f, 3.5f, 65f), 2),

            new(new(45f, 49.4f, -32.5f), new(6f, 5f, 6.5f), 2),
            new(new(30f, 49.4f, 32.5f), new(6f, 5f, 6.5f), 2),
            new(new(15f, 49.4f, -32.5f), new(6f, 5f, 6.5f), 2),
            new(new(-15f, 49.4f, 32.5f), new(6f, 5f, 6.5f), 2),
            new(new(-30f, 49.4f, -32.5f), new(6f, 5f, 6.5f), 2),
            new(new(-45f, 49.4f, 32.5f), new(6f, 5f, 6.5f), 2),

            new(new(-9f,21.4f,0),new(1,47.8f,16.5f)),
            new(new(9f,21.4f,0),new(1,47.8f,16.5f)),
            new(new(0f,21.4f,-9),new(16.8f,47.5f,1f)),
            new(new(0f,26f,9),new(16.8f,40f,1f)),

            //divisores
            new(new(38f,5.2f,0),new(1f, 10.2f,48f),2),
            new(new(-38f,5.2f,0),new(1f, 10.2f,48f),2),
            new(new(0f,5.2f,38f),new(48f, 10.2f,1f),2),
            new(new(-0f,5.2f,-38f),new(48f, 10.2f,1f),2),

            new(new(105f,10.3f,0),new(135.75f,20.4f,1f),2),
            new(new(252f,10.3f,0),new(135.75f,20.4f,1f),2),
            new(new(-105f,10.3f,0),new(135.75f,20.4f,1f),2),
            new(new(-252f,10.3f,0),new(135.75f,20.4f,1f),2),
            new(new(0,10.3f,105f),new(1f,20.4f,135.75f),2),
            new(new(0f,10.3f,252f),new(1f,20.4f,135.75f),2),
            new(new(0,10.3f,-105f),new(1f,20.4f,135.75f),2),
            new(new(0f,10.3f,-252f),new(1f,20.4f,135.75f),2),

            new(new(320.5f, 15f, 0f), new(1f, 30f, 642f), 2),
            new(new(-320.5f, 15f, 0f), new(1f, 30f, 642f), 2),
            new(new(0f, 15f, 320.5f), new(642f, 30f, 1f), 2),
            new(new(0f, 15f, -320.5f), new(642f, 30f, 1f), 2),

            // centro - -
            new(new(-160.0f, 2.7f, -160.0f),new(2.3f, 5.2f, 2.3f),3),
            new(new(-160.0f, 1f, -160.0f),new(7.0f, 1.8f, 7.0f),3),

            // centro ++
            new(new(140.0f, 32.7f, 180.0f),new(2.3f, 5.2f, 2.3f),3),
            new(new(140.0f, 31f, 180.0f),new(7.0f, 1.8f, 7.0f),3),

            new(new(170,4,170),new(1.5f,1.5f,1.5f),2),
            new(new(165,8.5f,170),new(1.5f,1.5f,1.5f),2),
            new(new(165,13f,165),new(1.5f,1.5f,1.5f),2),
            new(new(160,17.5f,164),new(1.5f,1.5f,9.5f),2),
            new(new(160,22f,150),new(1.5f,1.5f,1.5f),2),
            new(new(155,26.5f,145),new(9.5f,1.5f,1.5f),2),
            new(new(140,30.5f,145),new(1.5f,1.5f,1.5f),2),
            new(new(140,30.5f,151.5f),new(1.5f,1.5f,1.5f),2),
            new(new(135,30.5f,158),new(1.5f,1.5f,1.5f),2),
            new(new(140,30.5f,164.5f),new(1.5f,1.5f,1.5f),2),
            new(new(145,30.5f,171),new(1.5f,1.5f,1.5f),2),

            // centro -+
            new(new(-160.0f, 2.7f, 160.0f),new(2.3f, 5.2f, 2.3f),3),
            new(new(-160.0f, 1f, 160.0f),new(7.0f, 1.8f, 7.0f),3),

            new(new(-160f, 15.65f, 248.75f),new(35f, 1.8f, 142.5f),4),
            new(new(-160f, 15.65f, 71.25f),new(35f, 1.8f, 142.5f),4),
            new(new(-90.25f, 15.65f, 19f),new(104.5f, 1.8f, 38f),4),
            new(new(-248.75f, 15.65f, 160f),new(142.5f, 1.8f, 320f),4),
            new(new(-71.25f, 15.65f, 179f),new(142.5f, 1.8f, 282f),4),

            //  + -
            new(new(28,1.85f,-179),new(26,3.5f,310-38f))
        ];

        // ++
        for (int x = 300; x >= 20; x -= 20)
        {
            for (int z = 300; z >= 20; z -= 20)
            {
                if (x<=180 && z<=180 && x>=140 && z>=140 || x <=40 && z<=40) continue;
                plat.Add(new(new(x,3.35f,z),new(7f, 6.5f, 7f), 2));
            }
        }
        
        // --
        for (int x = -300; x <= -20; x += 30)
        {
            for (int z = -300; z <= -20; z += 30)
            {
                if (x>=-180 && z>=-180 && x<=-140 && z<=-140 || x >=-40 && z>=-40) continue;
                plat.Add(new(new(x,2.7f,z),new(2.3f, 5.2f, 2.3f), 3));
                plat.Add(new(new(x, 6.1f, z),new(8f, 1.8f, 8f),3));
            }
        }
        for (int x = -285; x <= -20; x += 30)
        {
            for (int z = -285; z <= -20; z += 30)
            {
                if (x>=-180 && z>=-180 && x<=-140 && z<=-140 || x >=-40 && z>=-40) continue;
                plat.Add(new(new(x, 10.6f, z),new(11f, 1.8f, 11f),3));
            }
        }

        // - +
        for (float x = -317.5f; x <= -2.5f; x += 35f)
        {
            for (float z = 317.5f; z >= 2.5f; z -= 35f)
            {
                if (x >= -40f && z <= 40f) continue;
                if (x==-177.5 && z==2.5 || z==177.5 && x ==-2.5 ) continue;

                if (x == -2.5)
                {
                    plat.Add(new(new(x, 5.35f, z), new(28f, 10.5f, 1f), 2));
                    plat.Add(new(new(x, 7.6f, z), new(1f, 15f, 28f), 2));
                    continue;
                }
                if (z == 2.5)
                {
                    plat.Add(new(new(x, 7.6f, z), new(28f, 15f, 1f), 2));
                    plat.Add(new(new(x, 5.35f, z), new(1f, 10.5f, 28f), 2));
                    continue;
                }

                plat.Add(new(new(x, 7.6f, z), new(28f, 15.4f, 1f), 2));
                plat.Add(new(new(x, 7.6f, z), new(1f, 15.4f, 28f), 2));
            }
        }
        for (int x = -300; x <= -20; x += 35)
        {
            for (int z = 300; z >= 20; z -= 35)
            {
                // if (x>=-180 && z<=180 && x<=-140 && z>=140 || x >=-40 && z<=40) continue;
                if (x >=-40 && z<=40 || x==-160 && z==160) continue;
                plat.Add(new(new(x,7.6f,z),new(1.3f, 15.4f, 1.3f), 4));
            }
        }

        // + -
        for (var x = 318; x > 38; x-=29)
        {
            plat.Add(new(new(x,1.85f,-160),new(26,3.5f,310),1));
        }

        for (int x = 289; x >= 28; x -= 29)
        {
            for (int z = -297; z <= -10; z += 23)
            {
                if (x <=28 && z>=-50 ) continue;
                plat.Add(new(new(x,5.25f,z),new(1f, 3.5f, 7f), 2));
            }
        }

        List<Item> orbs = [
            new(new(-68.0f, 62.5f, 68.0f),Tipo.HP),

            new(new(252f,22.3f,0),Tipo.Tiro),
            new(new(-152f,22.3f,0),Tipo.Tiro),

            new(new(0f,22.3f,-252f),Tipo.HP),
            new(new(0,22.3f,152f),Tipo.HP),

            new(new(-160.0f, 6.4f, -160.0f),Tipo.HP),

            new(new(-160.0f, 6.4f, 160.0f),Tipo.Tiro),

            new(new(129.0f, 2f, -160.0f),Tipo.Tiro),

            new(new(140.0f, 36.5f, 180.0f),Tipo.Shield)
        ];

        Botao Log = new(new Vector2(372.5f, 200), new Vector2(155, 75), Color.DarkGray, "Login");
        Botao Criar = new(new Vector2(360, 300), new Vector2(180, 75), Color.DarkGray, "Cadastrar");
        Botao Back = new(new Vector2(60, 60), new Vector2(80, 40), Color.DarkGray, "×");
        Botao V = new(new Vector2(620, 285), new Vector2(40, 40), Color.DarkGray, "o");
        Botao Send = new(new Vector2(372.5f, 400), new Vector2(155, 75), Color.DarkGreen, "Enviar");
    

        Dictionary<int,Player> inimigos = [];

        Raylib.PlayMusicStream(music_act);
        // float dano = 0;
        Raylib.SetTargetFPS(60);
        float timer_rede = 0;
        while (!Raylib.WindowShouldClose())
        {
            TrocarM(ref music_act,menu);
            while (!Raylib.WindowShouldClose() && !logado && !teste)
            {
                Raylib.UpdateMusicStream(music_act);
                Vector2 mouse_pos = Raylib.GetMousePosition();
                if (Raylib.IsKeyPressed(KeyboardKey.K)){teste = true; jojo = new(new(0f, 1f, 0f), 3,false);}
                if (Raylib.CheckCollisionPointRec(mouse_pos, Log.rec))
                {
                    Log.cor = Color.Gray;
                    if(Raylib.IsMouseButtonPressed(0)) {login=true;text="Preencha";break;}
                } else Log.cor = Color.DarkGray;

                if (Raylib.CheckCollisionPointRec(mouse_pos, Criar.rec))
                {
                    Criar.cor = Color.Gray;
                    if(Raylib.IsMouseButtonPressed(0)) {create=true;text="Preencha para Cadastrar";break;}
                } else Criar.cor = Color.DarkGray;

                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Blue);
                Raylib.DrawText("aperte 'K' para testar",10,700,20,Color.DarkGray);
                Log.Desenhar();
                Criar.Desenhar();
                Raylib.EndDrawing();
            }
            while (!Raylib.WindowShouldClose() && login)
            {
                Raylib.UpdateMusicStream(music_act);
                Vector2 mouse_pos = Raylib.GetMousePosition();
                // botoes
                if (Raylib.CheckCollisionPointRec(mouse_pos, Back.rec))
                {
                    Back.cor = Color.Red;
                    Back.textC = Color.White;
                    if(Raylib.IsMouseButtonPressed(0)) {login=false;T.text = "";S.text = "";break;}
                } else {Back.cor = Color.DarkGray;Back.textC = Color.Black;}

                if (Raylib.CheckCollisionPointRec(mouse_pos, V.rec))
                {
                    V.cor = Color.Gray;
                    if(Raylib.IsMouseButtonPressed(0)) {S.visivel=!S.visivel;V.text=S.visivel?"o":"ø";}
                } else V.cor = Color.DarkGray;

                if (Raylib.CheckCollisionPointRec(mouse_pos, Send.rec))
                {
                    Send.cor = Color.Green;
                    if(Raylib.IsMouseButtonPressed(0))
                    {
                        var (sucesso, retorno, ID) = EnviarLoginTCP(ip, porta,"LOGIN", T.text, S.text);
                        if (sucesso)
                        {
                            token = retorno;
                            jojo.id = ID;
                            (jojo.onde,jojo.olhando) = PosInic(jojo.id);

                            inimigos.Clear();
                            for (var i = 1;i<45;i++)
                            {
                                if (i == jojo.id) continue;
                                inimigos.Add(i,new(new(0,0,0),3){id = i});
                                (inimigos[i].onde,inimigos[i].olhando) = PosInic(i);
                            }

                            rede.Enviar($"CONNECT:{jojo.id}:{token}");
                            sala = false;
                            login = false;
                            logado = true;
                            aguardando = true;
                            break;
                        }
                        else
                        {
                            text = retorno;
                        }
                    }
                } else Send.cor = Color.DarkGreen;

                // textarea

                if (Raylib.IsMouseButtonPressed(MouseButton.Left))
                {
                    T.apertado = Raylib.CheckCollisionPointRec(mouse_pos, T.area);
                }
                T.Receba();

                if (Raylib.IsMouseButtonPressed(MouseButton.Left))
                {
                    S.apertado = Raylib.CheckCollisionPointRec(mouse_pos, S.area);
                }
                S.Receba();

                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Blue);
                Raylib.DrawText("Info", 20, 585, 10, Color.Black);
                Raylib.DrawText("Nome:", 230, 180, 15, Color.Black);
                Raylib.DrawText("Senha:", 230, 265, 15, Color.Black);
                Raylib.DrawText(text, 20, 600, 10, Color.Black);
                Send.Desenhar();
                Back.Desenhar();
                V.Desenhar();
                T.Aparecer();
                S.Aparecer();
                Raylib.EndDrawing();
            }

            while (!Raylib.WindowShouldClose() && create)
            {
                Raylib.UpdateMusicStream(music_act);
                Vector2 mouse_pos = Raylib.GetMousePosition();
                // botoes
                if (Raylib.CheckCollisionPointRec(mouse_pos, Back.rec))
                {
                    Back.cor = Color.Red;
                    Back.textC = Color.White;
                    if(Raylib.IsMouseButtonPressed(0) || Raylib.IsKeyPressed(KeyboardKey.K)) {create=false;T.text = "";S.text = "";break;}
                } else {Back.cor = Color.DarkGray;Back.textC = Color.Black;}

                if (Raylib.CheckCollisionPointRec(mouse_pos, V.rec))
                {
                    V.cor = Color.Gray;
                    if(Raylib.IsMouseButtonPressed(0)) {S.visivel=!S.visivel;V.text=S.visivel?"o":"ø";}
                } else V.cor = Color.DarkGray;

                if (Raylib.CheckCollisionPointRec(mouse_pos, Send.rec))
                {
                    Send.cor = Color.Green;
                    if(Raylib.IsMouseButtonPressed(0))
                    {
                        var (sucesso, retorno, ID) = EnviarLoginTCP(ip, porta,"REGISTER", T.text, S.text);
                        if (sucesso)
                        {
                            login = true;
                            create = false;
                            text = "login na conta que criou";
                            break;
                        }
                        else
                        {
                            text = retorno;
                        }
                    }
                } else Send.cor = Color.DarkGreen;

                // textarea

                if (Raylib.IsMouseButtonPressed(MouseButton.Left))
                {
                    T.apertado = Raylib.CheckCollisionPointRec(mouse_pos, T.area);
                }
                T.Receba();

                if (Raylib.IsMouseButtonPressed(MouseButton.Left))
                {
                    S.apertado = Raylib.CheckCollisionPointRec(mouse_pos, S.area);
                }
                S.Receba();

                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Blue);
                Raylib.DrawText("Info", 20, 585, 10, Color.Black);
                Raylib.DrawText("Nome:", 230, 180, 15, Color.Black);
                Raylib.DrawText("Senha:", 230, 265, 15, Color.Black);
                Raylib.DrawText(text, 20, 600, 10, Color.Black);
                Send.Desenhar();
                Back.Desenhar();
                V.Desenhar();
                T.Aparecer();
                S.Aparecer();
                Raylib.EndDrawing();
            }

            while (!Raylib.WindowShouldClose() && aguardando)
            {
                Raylib.UpdateMusicStream(music_act);
                Vector2 mouse_pos = Raylib.GetMousePosition();
                float dt = Raylib.GetFrameTime();
                timer_rede += dt;
                if (timer_rede >= 0.5f)
                {
                    timer_rede = 0;
                    rede.Enviar($"CONNECT:{jojo.id}:{token}");
                }


                foreach (var msg in rede.ReceberTodos())
                {
                    if (msg == "200")
                    {
                        rede.conectado = true;
                        sala = true;
                    }
                    else if (msg == "START")
                    {
                        aguardando = false;
                        em_partida = true;
                        break;
                    }
                    else if (msg is "401" or "403" or "503")
                    {
                        text = msg switch
                        {
                            "403" => "Partida já iniciou.",
                            "503" => "Sala cheia (44/44).",
                            _ => "Token expirado ou inválido."
                        };
                        aguardando = false;
                        logado = false;
                        login = true;
                        break;
                    }
                }

                if (Raylib.CheckCollisionPointRec(mouse_pos, Back.rec))
                {
                    Back.cor = Color.Red;
                    Back.textC = Color.White;
                    if(Raylib.IsMouseButtonPressed(0)) {
                        if (rede.conectado) rede.Enviar($"DISCONNECT:{jojo.id}:{token}");
                        rede.conectado = false;
                        aguardando = false;
                        logado = false;
                        break;
                    }
                } else {Back.cor = Color.DarkGray;Back.textC = Color.Black;}

                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Blue);
                string status_sala = sala? $"Conectado (ID {jojo.id})! Aguardando 'start' no servidor...": "Autenticando UDP...";
                Raylib.DrawText(status_sala, 180, 350, 24, Color.White);
                Back.Desenhar();
                Raylib.EndDrawing();
            }
            
            while (!Raylib.WindowShouldClose() && jojo.vida > 0 && em_partida)
            {
                if (vivos >= 3)
                {
                    TrocarM(ref music_act, partM);
                    Raylib.UpdateMusicStream(music_act);
                } else
                {
                    TrocarM(ref music_act, v2);
                    Raylib.UpdateMusicStream(music_act);
                }
                float dt = Raylib.GetFrameTime();
                // dano += 1 * dt;
                // if (dano> 1){jojo.vida -= 1;dano = 0;}
                jojo.cair(dt);
                jojo.pisar(plat);
                jojo.colectItem(orbs,rede);
                jojo.takeDano(inimigos,dt,rede);
                
                if (Raylib.IsKeyPressed(KeyboardKey.Left)) jojo.olhando = jojo.olhando - 1 >= 0?jojo.olhando - 1:Direcao.FrenteE;
                if (Raylib.IsKeyPressed(KeyboardKey.Right)) jojo.olhando = jojo.olhando + 1 <= Direcao.FrenteE?jojo.olhando + 1:Direcao.Frente;
                if (Raylib.IsKeyPressed(KeyboardKey.Space) && !jojo.atirando && jojo.munição >= 1) 
                { 
                    jojo.atirando = true; 
                    jojo.munição -= 1;
                    jojo.ataque(plat);

                    rede.Enviar(string.Format(CultureInfo.InvariantCulture, "SHOT:{0}|{1:F2}|{2:F2}|{3:F2}|{4:F2}|{5:F2}|{6:F2}", jojo.id, jojo.cord_de_ini.X, jojo.cord_de_ini.Y, jojo.cord_de_ini.Z, jojo.cord_de_fim.X, jojo.cord_de_fim.Y, jojo.cord_de_fim.Z));
                }
                if (Raylib.IsKeyPressed(KeyboardKey.V) && !jojo.act_shield && jojo.shield >= 3) jojo.act_shield = true;
                
                if (Raylib.IsKeyDown(KeyboardKey.W)) {jojo.mover(dt, 0,plat); jojo.acl = true;}
                if (Raylib.IsKeyDown(KeyboardKey.S)) {jojo.mover(dt, 1, plat); jojo.acl = true;}
                if (Raylib.IsKeyDown(KeyboardKey.A)) {jojo.mover(dt, 2,plat); jojo.acl = true;}
                if (Raylib.IsKeyDown(KeyboardKey.D)) {jojo.mover(dt, 3,plat); jojo.acl = true;}
                if (Raylib.IsKeyDown(KeyboardKey.Up) && !jojo.pulando)
                {
                    jojo.saut_carregando = true;
                    jojo.saut_carga += 20f*dt;
                    if (jojo.saut_carga > 66f) jojo.saut_carga = 66f;
                    
                }
                else if (Raylib.IsKeyReleased(KeyboardKey.Up) && jojo.saut_carregando) {jojo.pulando = true; jojo.saut_carregando = false;}
                if (jojo.pulando) {jojo.Pulo(dt); jojo.aiMinhaCabeca(plat);}

                if (jojo.acl)
                {
                    jojo.acl = false;
                    jojo.vel += 4.5f * dt;
                    if (jojo.vel > 26.5f) jojo.vel = 26.5f;
                    
                } else jojo.vel = 10f;

                jo_offset = jojo.olhando switch
                {
                    Direcao.Frente => new(0f, 0f, -7f),
                    Direcao.FrenteD => new(5f, 0f, -5.0f),
                    Direcao.Direita => new(7f, 0f, 0.0f),
                    Direcao.TrasD => new(5f, 0f, 5.0f),
                    Direcao.Tras => new(0f, 0f, 7.0f),
                    Direcao.TrasE => new(-5f, 0f, 5.0f),
                    Direcao.Esquerda => new(-7f, 0f, 0.0f),
                    Direcao.FrenteE => new(-5f, 0f, -5.0f),     
                    _ => new(0f, 0f, -7.0f)
                };

                // cameraOffset = new(0f, 16f, 10f);
                camera_offset = jojo.olhando switch
                {
                    Direcao.Frente => new(0f, 3f, 6f),
                    Direcao.FrenteD => new(-4.24f, 3f, 4.24f),
                    Direcao.Direita => new(-6f, 3f, 0.0f),
                    Direcao.TrasD => new(-4.24f, 3f, -4.24f),
                    Direcao.Tras => new(0f, 3f, -6.0f),
                    Direcao.TrasE => new(4.24f, 3f, -4.24f),
                    Direcao.Esquerda => new(6f, 3f, 0.0f),
                    Direcao.FrenteE => new(4.24f, 3f, 4.24f),     
                    _ => new(0f, 3f, 4.24f)
                };

                camera.Target = jojo.onde + jo_offset;
                
                camera.Position = jojo.onde + camera_offset;

                Vector3 origem_cam = jojo.onde + new Vector3(0f, 0.8f, 0f);
                Vector3 vetor_cam = camera.Position - origem_cam;
                float dist_cam = vetor_cam.Length();
                Vector3 dir_cam = Vector3.Normalize(vetor_cam);

                Ray ray_camera = new(origem_cam, dir_cam);

                foreach (var i in plat)
                {
                    if (Cubo.Distancia(jojo.hitbox[0], i.hitbox[0]) > 15f) continue;

                    RayCollision colisao_cam = Raylib.GetRayCollisionBox(ray_camera, i.hitbox[0]);
                    if (colisao_cam.Hit && colisao_cam.Distance < dist_cam)
                    {
                        dist_cam = colisao_cam.Distance;
                        camera.Position = colisao_cam.Point - (dir_cam * 0.4f);
                    }
                }

                // Raylib.UpdateCamera(ref camera, CameraMode.Orbital);

                if (jojo.munição < 3) jojo.munição += jojo.munição>= 1?0.85f * dt:0.48f * dt;

                // if (jojo.onde.Y < -40) jojo.vida -= 1;

                if (jojo.act_shield)
                {
                    jojo.shield -= 1.5f*dt;
                    if (jojo.shield <= 0)
                    {
                        jojo.shield = 0;
                        jojo.act_shield = false;
                        jojo.max_shield = 3f;
                    }
                } else if (jojo.shield <= 3)
                {
                    jojo.shield += 0.25f*dt;
                    if (jojo.shield >= 3) jojo.shield = 3;
                }

                Raylib.BeginDrawing();
                Raylib.ClearBackground(new Color(48, 50, 164,255));
                Raylib.BeginMode3D(camera);

                foreach (var i in plat)
                {
                    if (Cubo.Distancia(jojo.hitbox[0], i.hitbox[0])> 35f || i.tipo == 4) continue;
                    i.aparecer();
                }

                if (jojo.atirando)
                {
                    jojo.time_tiro += dt;
                    Raylib.DrawLine3D(jojo.cord_de_ini,jojo.cord_de_fim,Color.Orange);
                    Raylib.DrawSphere(jojo.cord_de_fim,0.09f,Color.Orange);
                    if (jojo.time_tiro > 0.25f) {jojo.atirando = false;jojo.time_tiro=0;}
                }

                foreach (var i in orbs)
                {
                    if(Cubo.Distancia(jojo.hitbox[0],i.hitbox) > 35 || i.coletado) continue;
                    i.aparecer();
                }

                foreach (var i in inimigos.Values)
                {
                    if (i.mini_imuni.Item2 > 0f)
                    {
                        i.mini_imuni.Item2 -= dt;
                        if (i.mini_imuni.Item2 < 0f) i.mini_imuni.Item2 = 0f;
                    }


                    if (i.vida <= 0)
                    {
                        i.time_mort += dt;
                        if (i.time_mort >= 1.0f) continue;
                    }
                    if ( Cubo.Distancia(jojo.hitbox[0],i.hitbox[0]) > 35 || !i.conectado) continue;
                    i.aparecer();
                }
                foreach (var i in inimigos.Values)
                {
                    if (i.atirando)
                    {
                        if ( Cubo.Distancia(jojo.hitbox[0],new BoundingBox(i.cord_de_ini,i.cord_de_ini)) > 35 || Cubo.Distancia(jojo.hitbox[0],new BoundingBox(i.cord_de_fim,i.cord_de_fim)) > 35 || !i.conectado) continue;
                        i.time_tiro += dt;
                        Raylib.DrawLine3D(i.cord_de_ini,i.cord_de_fim,Color.Red);
                        Raylib.DrawSphere(i.cord_de_fim,0.09f,Color.Red);
                        if (i.time_tiro > 0.25f) {i.atirando = false;i.time_tiro=0;}
                    }
                    
                }

                Raylib.DrawSphere(jojo.onde, -33.0f, new Color(48, 50, 164,255)); 
                Raylib.DrawSphere(jojo.onde, -30.0f, new Color(48, 50, 164, 160)); 
                Raylib.DrawSphere(jojo.onde, -26.0f, new Color(48, 50, 164, 80));

                foreach (var i in plat)
                {
                    if (Cubo.Distancia(jojo.hitbox[0], i.hitbox[0])> 31f || i.tipo != 4) continue;
                    i.aparecer();
                }

                jojo.aparecer();

                Raylib.EndMode3D();
                
                Raylib.DrawRectangleV(new Vector2(848, 58 ),new Vector2(24, 94), Color.Black);
                Raylib.DrawRectangleV(new Vector2(850, 60 + (30*3 - 30*jojo.vida)>=60?60 + (30*3 - 30*jojo.vida):60),new Vector2(20, 30*jojo.vida<=90?30*jojo.vida:90f), jojo.vida>1 ? Color.Lime: Color.Red);
                
                Raylib.DrawRectangleV(new Vector2(48, 58 ),new Vector2(24, 94), Color.Black);
                Raylib.DrawRectangleV(new Vector2(50, 60f +(90f - (90f*Math.Clamp(jojo.shield / jojo.max_shield, 0f, 1f)))),new Vector2(20,  90f*Math.Clamp(jojo.shield / jojo.max_shield, 0f, 1f)), jojo.act_shield? new(193,249,255,255):jojo.shield>4? Color.Blue:new(126,236,255,255));
                Raylib.DrawText($"Shield", 32, 155, 20, Color.DarkGray);

                Raylib.DrawText($"X: {(int)jojo.onde.X};Y: {(int)jojo.onde.Y};Z: {(int)jojo.onde.Z}", 10, 10, 20, Color.DarkGray);
                Raylib.DrawText($"tiros: {(int)jojo.munição}/3", 10, 30, 20, Color.DarkGray);
                Raylib.DrawText($"{jojo.vida}/3", 835, 155, 20, Color.DarkGray);

                Raylib.DrawText($"Jogadores restantes: {vivos}", 325, 10, 20, Color.DarkGray);
                Raylib.DrawText($"Kills: {p_kill}", 410, 27, 20, Color.DarkGray);

                Raylib.EndDrawing();

                timer_rede += dt;
                if (timer_rede >= 0.04f)
                {
                    timer_rede = 0f;
                    rede.Enviar(string.Format(CultureInfo.InvariantCulture, "STATE:{0}|{1:F2}|{2:F2}|{3:F2}|{4}|{5}", jojo.id, jojo.onde.X, jojo.onde.Y, jojo.onde.Z, (int)jojo.olhando, jojo.act_shield ? 1 : 0));
                }
                foreach (var msg in rede.ReceberTodos())
                {
                    if (msg.StartsWith("I") && msg.EndsWith(":true"))
                    {
                        if (int.TryParse(msg.Substring(1, msg.IndexOf(':') - 1), out int num_item))
                        {
                            if (num_item >= 1 && num_item <= orbs.Count)
                                orbs[num_item - 1].coletado = true;
                        }
                        continue;
                    }
                    if (msg.StartsWith("PLAYERS:"))
                    {
                        if (int.TryParse(msg.Substring("PLAYERS:".Length), out int qtd))
                        {
                            vivos = qtd;
                        }
                        continue;
                    }
                    if (msg.StartsWith("RESULT:"))
                    {
                        string[] res = msg.Substring("RESULT:".Length).Split('|');
                        if (res.Length >= 5)
                        {
                            result = res[0];
                            p_kill = int.Parse(res[1]);
                            pontos_totais = res[2];
                            vitorias = res[3];
                            

                            if (result == "VITORIA")
                            {
                                pos_partida = 1;
                                em_partida = false;
                            }
                        }
                        continue;
                    }

                    string[] partes = msg.Split(':', 3);
                    if (partes.Length < 3) continue;

                    string tipo = partes[0];
                    string[] dados = partes[2].Split('|');

                    if (tipo == "STATE" && dados.Length == 6 && int.TryParse(dados[0], out int id_inimigo))
                    {
                        if (inimigos.TryGetValue(id_inimigo, out var ini))
                        {
                            ini.onde = new Vector3(
                                float.Parse(dados[1], CultureInfo.InvariantCulture),
                                float.Parse(dados[2], CultureInfo.InvariantCulture),
                                float.Parse(dados[3], CultureInfo.InvariantCulture)
                            );
                            ini.olhando = (Direcao)int.Parse(dados[4]);
                            ini.act_shield = dados[5] == "1";
                            ini.conectado = true;

                        }
                    }
                    else if (tipo == "SHOT" && dados.Length == 7 && int.TryParse(dados[0], out int id_atirador))
                    {
                        if (inimigos.TryGetValue(id_atirador, out var atirador) && !atirador.atirando)
                        {
                            atirador.cord_de_ini = new Vector3(
                                float.Parse(dados[1], CultureInfo.InvariantCulture),
                                float.Parse(dados[2], CultureInfo.InvariantCulture),
                                float.Parse(dados[3], CultureInfo.InvariantCulture)
                            );
                            atirador.cord_de_fim = new Vector3(
                                float.Parse(dados[4], CultureInfo.InvariantCulture),
                                float.Parse(dados[5], CultureInfo.InvariantCulture),
                                float.Parse(dados[6], CultureInfo.InvariantCulture)
                            );
                            atirador.atirando = true;
                            atirador.acertooou = false;
                            atirador.time_tiro = 0;
                        }
                    }
                    else if (tipo == "HIT" && dados.Length == 2 && int.TryParse(dados[0], out int id_atirador_h) && int.TryParse(dados[1], out int id_atingido))
                    {
                        if (inimigos.TryGetValue(id_atingido, out var atingido))
                        {
                            atingido.mini_imuni.Item2 = 0.2f;
                        }
                        if (id_atirador_h == jojo.id)
                        {
                            dano++;
                        }
                    }
                    else if (tipo == "KILL" && dados.Length == 2 && int.TryParse(dados[0], out int id_eliminador) && int.TryParse(dados[1], out int id_eliminado))
                    {
                        if (id_eliminador == jojo.id)
                        {
                            p_kill++;
                            dano++;
                            jojo.vida++;
                            if (jojo.vida >= 5) jojo.vida = 5;
                        }
                        if (inimigos.TryGetValue(id_eliminado, out var morto))
                        {
                            morto.vida = 0;
                            morto.act_shield = false;
                            morto.time_mort = 0f;
                        }
                    }

                }
            }

            while (!Raylib.WindowShouldClose() && jojo.vida > 0 && teste)
            {
                TrocarM(ref music_act, partM);
                Raylib.UpdateMusicStream(music_act);
                float dt = Raylib.GetFrameTime();
                // dano += 1 * dt;
                // if (dano> 1){jojo.vida -= 1;dano = 0;}
                jojo.cair(dt);
                jojo.pisar(plat);
                jojo.colectItem(orbs,rede);
                
                
                if (Raylib.IsKeyPressed(KeyboardKey.Left)) jojo.olhando = jojo.olhando - 1 >= 0?jojo.olhando - 1:Direcao.FrenteE;
                if (Raylib.IsKeyPressed(KeyboardKey.Right)) jojo.olhando = jojo.olhando + 1 <= Direcao.FrenteE?jojo.olhando + 1:Direcao.Frente;
                if (Raylib.IsKeyPressed(KeyboardKey.Space) && !jojo.atirando && jojo.munição >= 1) { jojo.atirando = true; jojo.munição -= 1;jojo.ataque(plat);}
                if (Raylib.IsKeyPressed(KeyboardKey.V) && !jojo.act_shield && jojo.shield >= 3) jojo.act_shield = true;
                if (Raylib.IsKeyPressed(KeyboardKey.K)) {teste = false; result = "VITORIA";}
                if (Raylib.IsKeyPressed(KeyboardKey.J)) {teste = false; jojo.vida = 0;}
                
                if (Raylib.IsKeyDown(KeyboardKey.W)) {jojo.mover(dt, 0,plat); jojo.acl = true;}
                if (Raylib.IsKeyDown(KeyboardKey.S)) {jojo.mover(dt, 1, plat); jojo.acl = true;}
                if (Raylib.IsKeyDown(KeyboardKey.A)) {jojo.mover(dt, 2,plat); jojo.acl = true;}
                if (Raylib.IsKeyDown(KeyboardKey.D)) {jojo.mover(dt, 3,plat); jojo.acl = true;}
                if (Raylib.IsKeyDown(KeyboardKey.Up) && !jojo.pulando)
                {
                    jojo.saut_carregando = true;
                    jojo.saut_carga += 20f*dt;
                    if (jojo.saut_carga > 66f) jojo.saut_carga = 66f;
                    
                }

                else if (Raylib.IsKeyReleased(KeyboardKey.Up) && jojo.saut_carregando) {jojo.pulando = true; jojo.saut_carregando = false;}
                if (jojo.pulando) {jojo.Pulo(dt); jojo.aiMinhaCabeca(plat);}

                if (jojo.acl)
                {
                    jojo.acl = false;
                    jojo.vel += 4.5f * dt;
                    if (jojo.vel > 26.5f) jojo.vel = 26.5f;
                    
                } else jojo.vel = 10f;

                jo_offset = jojo.olhando switch
                {
                    Direcao.Frente => new(0f, 0f, -7f),
                    Direcao.FrenteD => new(5f, 0f, -5.0f),
                    Direcao.Direita => new(7f, 0f, 0.0f),
                    Direcao.TrasD => new(5f, 0f, 5.0f),
                    Direcao.Tras => new(0f, 0f, 7.0f),
                    Direcao.TrasE => new(-5f, 0f, 5.0f),
                    Direcao.Esquerda => new(-7f, 0f, 0.0f),
                    Direcao.FrenteE => new(-5f, 0f, -5.0f),     
                    _ => new(0f, 0f, -7.0f)
                };

                // cameraOffset = new(0f, 16f, 10f);
                camera_offset = jojo.olhando switch
                {
                    Direcao.Frente => new(0f, 3f, 6f),
                    Direcao.FrenteD => new(-4.24f, 3f, 4.24f),
                    Direcao.Direita => new(-6f, 3f, 0.0f),
                    Direcao.TrasD => new(-4.24f, 3f, -4.24f),
                    Direcao.Tras => new(0f, 3f, -6.0f),
                    Direcao.TrasE => new(4.24f, 3f, -4.24f),
                    Direcao.Esquerda => new(6f, 3f, 0.0f),
                    Direcao.FrenteE => new(4.24f, 3f, 4.24f),     
                    _ => new(0f, 3f, 4.24f)
                };

                camera.Target = jojo.onde + jo_offset;
                
                camera.Position = jojo.onde + camera_offset;

                Vector3 origem_cam = jojo.onde + new Vector3(0f, 0.8f, 0f);
                Vector3 vetor_cam = camera.Position - origem_cam;
                float dist_cam = vetor_cam.Length();
                Vector3 dir_cam = Vector3.Normalize(vetor_cam);

                Ray ray_camera = new(origem_cam, dir_cam);

                foreach (var i in plat)
                {
                    if (Cubo.Distancia(jojo.hitbox[0], i.hitbox[0]) > 15f) continue;

                    RayCollision colisao_cam = Raylib.GetRayCollisionBox(ray_camera, i.hitbox[0]);
                    if (colisao_cam.Hit && colisao_cam.Distance < dist_cam)
                    {
                        dist_cam = colisao_cam.Distance;
                        camera.Position = colisao_cam.Point - (dir_cam * 0.4f);
                    }
                }

                // Raylib.UpdateCamera(ref camera, CameraMode.Orbital);

                if (jojo.munição < 3) jojo.munição += jojo.munição>= 1?0.85f * dt:0.48f * dt;

                if (jojo.onde.Y < -40) jojo.vida -= 1;

                if (jojo.act_shield)
                {
                    jojo.shield -= 1.5f*dt;
                    if (jojo.shield <= 0)
                    {
                        jojo.shield = 0;
                        jojo.act_shield = false;
                        jojo.max_shield = 3f;
                    }
                } else if (jojo.shield <= 3)
                {
                    jojo.shield += 0.25f*dt;
                    if (jojo.shield >= 3) jojo.shield = 3;
                }

                Raylib.BeginDrawing();
                Raylib.ClearBackground(new Color(48, 50, 164,255));
                Raylib.BeginMode3D(camera);

                foreach (var i in plat)
                {
                    if (Cubo.Distancia(jojo.hitbox[0], i.hitbox[0])> 35f || i.tipo == 4) continue;
                    i.aparecer();
                }

                if (jojo.atirando)
                {
                    jojo.time_tiro += dt;
                    Raylib.DrawLine3D(jojo.cord_de_ini,jojo.cord_de_fim,Color.Orange);
                    Raylib.DrawSphere(jojo.cord_de_fim,0.09f,Color.Orange);
                    if (jojo.time_tiro > 0.25f) {jojo.atirando = false;jojo.time_tiro=0;}
                }

                foreach (var i in orbs)
                {
                    if(Cubo.Distancia(jojo.hitbox[0],i.hitbox) > 35 || i.coletado) continue;
                    i.aparecer();
                }

                Raylib.DrawSphere(jojo.onde, -33.0f, new Color(48, 50, 164,255)); 
                Raylib.DrawSphere(jojo.onde, -30.0f, new Color(48, 50, 164, 160)); 
                Raylib.DrawSphere(jojo.onde, -26.0f, new Color(48, 50, 164, 80));

                foreach (var i in plat)
                {
                    if (Cubo.Distancia(jojo.hitbox[0], i.hitbox[0])> 31f || i.tipo != 4) continue;
                    i.aparecer();
                }

                jojo.aparecer();

                Raylib.EndMode3D();
                
                Raylib.DrawRectangleV(new Vector2(848, 58 ),new Vector2(24, 94), Color.Black);
                Raylib.DrawRectangleV(new Vector2(850, 60 + (30*3 - 30*jojo.vida)>=60?60 + (30*3 - 30*jojo.vida):60),new Vector2(20, 30*jojo.vida<=90?30*jojo.vida:90f), jojo.vida>1 ? Color.Lime: Color.Red);
                
                Raylib.DrawRectangleV(new Vector2(48, 58 ),new Vector2(24, 94), Color.Black);
                Raylib.DrawRectangleV(new Vector2(50, 60f +(90f - (90f*Math.Clamp(jojo.shield / jojo.max_shield, 0f, 1f)))),new Vector2(20,  90f*Math.Clamp(jojo.shield / jojo.max_shield, 0f, 1f)), jojo.act_shield? new(193,249,255,255):jojo.shield>4? Color.Blue:new(126,236,255,255));
                Raylib.DrawText($"Shield", 32, 155, 20, Color.DarkGray);

                Raylib.DrawText($"X: {(int)jojo.onde.X};Y: {(int)jojo.onde.Y};Z: {(int)jojo.onde.Z}", 10, 10, 20, Color.DarkGray);
                Raylib.DrawText($"tiros: {(int)jojo.munição}/3", 10, 30, 20, Color.DarkGray);
                Raylib.DrawText($"{jojo.vida}/3", 835, 155, 20, Color.DarkGray);
                Raylib.DrawText($"Vencer: 'K'", 325, 10, 20, Color.DarkGray);
                Raylib.DrawText($"Perder: 'J'", 325, 27, 20, Color.DarkGray);

                Raylib.EndDrawing();
            }
            
            while (!Raylib.WindowShouldClose() && jojo.vida <= 0 && result != "VITORIA")
            {
                foreach (var msg in rede.ReceberTodos())
                {
                    if (msg.StartsWith("RESULT:"))
                    {
                        string[] res = msg.Substring("RESULT:".Length).Split('|');
                        if (res.Length >= 5)
                        {
                            result = res[0];
                            p_kill = int.Parse(res[1]);
                            pontos_totais = res[2];
                            vitorias = res[3];
                        }
                    }
                }
                TrocarM(ref music_act,derrota);
                Raylib.UpdateMusicStream(music_act);

                Vector2 mouse_pos = Raylib.GetMousePosition();
                if (Raylib.CheckCollisionPointRec(mouse_pos, Back.rec))
                {
                    Back.cor = Color.Red;
                    Back.textC = Color.White;
                    if(Raylib.IsMouseButtonPressed(0)) {Reset(); foreach (var o in orbs){o.coletado=false;}}
                } else {Back.cor = Color.DarkGray;Back.textC = Color.Black;}

                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Black);
                Raylib.DrawText($"YOU DIE!", 310, 190, 60, Color.White);
                Raylib.DrawText($"Dados da partida [ Colocação: {pos_partida} | kills: {p_kill} | Dano: {dano} ]",10,500,20,Color.White);
                Raylib.DrawText($"Carreira [ Pontuação total: {pontos_totais} | vitórias: {vitorias} ]",10,540,20,Color.White);
                Back.Desenhar();
                Raylib.EndDrawing();
            }
            while (!Raylib.WindowShouldClose() && result == "VITORIA")
            {
                TrocarM(ref music_act,vict);
                Raylib.UpdateMusicStream(music_act);

                Vector2 mouse_pos = Raylib.GetMousePosition();
                if (Raylib.CheckCollisionPointRec(mouse_pos, Back.rec))
                {
                    Back.cor = Color.Red;
                    Back.textC = Color.White;
                    if(Raylib.IsMouseButtonPressed(0)) {Reset(); foreach (var o in orbs){o.coletado=false;}}
                } else {Back.cor = Color.DarkGray;Back.textC = Color.Black;}

                Raylib.BeginDrawing();
                Raylib.ClearBackground(new Color(255,127,39,255));
                Raylib.DrawText($"YOU WIN!", 310, 190, 60, Color.Gold);
                Raylib.DrawText($"Dados da partida [ Colocação: {pos_partida} | kills: {p_kill} | Dano: {dano} ]",10,500,20, Color.Gold);
                Raylib.DrawText($"Carreira [ Pontuação total: {pontos_totais} | vitórias: {vitorias} ]",10,540,20, Color.Gold);
                Back.Desenhar();
                Raylib.EndDrawing();
            }
            
        }
        if (rede.conectado) rede.Enviar($"DISCONNECT:{jojo.id}:{token}");
        
        Raylib.UnloadMusicStream(menu);
        Raylib.UnloadMusicStream(derrota);
        Raylib.UnloadMusicStream(v2);
        Raylib.UnloadMusicStream(vict);
        Raylib.UnloadMusicStream(partM);
        Raylib.CloseAudioDevice();
        Raylib.CloseWindow();
    }
    static void TrocarM(ref Music atual, Music nova)
    {
        if (nova.Stream.Buffer == IntPtr.Zero) return;
        if (atual.Stream.Buffer == nova.Stream.Buffer && Raylib.IsMusicStreamPlaying(atual))
            return;

        if (atual.Stream.Buffer != IntPtr.Zero)
            Raylib.StopMusicStream(atual);
        atual = nova;
        Raylib.PlayMusicStream(atual);
    }
    public static void Reset()
    {
        if (rede.conectado) rede.Enviar($"DISCONNECT:{jojo.id}:{token}");
        rede.conectado = false;
        jojo = new(new Vector3(0.0f, 1.35f, 0.0f), 3, false);
        login = false;
        create = false;
        logado = false;
        teste = false;
        text = "";
        token = "";
        em_partida = false;
        aguardando = false;
        sala = false;
        dano = 0;
        p_kill = 0;
        pos_partida = 0;
        vivos = 3;
        result = "";
        T = new(new(260, 200));
        S = new(new(260, 280));
    }
    static (Vector3 pos, Direcao dir) PosInic(int id) => id switch
    {
        1 => (new(314.0f, 1.35f, 289.0f), Direcao.Esquerda),
        2 => (new(300.0f, 1.35f, 228.0f), Direcao.Esquerda),
        3 => (new(314.0f, 1.35f, 164.0f), Direcao.Esquerda),
        4 => (new(300.0f, 1.35f, 105.0f), Direcao.Esquerda),
        5 => (new(314.0f, 1.35f, 41.0f), Direcao.Esquerda),
        6 => (new(289.0f, 1.35f, 314f), Direcao.Frente),
        7 => (new(228.0f, 1.35f, 300f), Direcao.Frente),
        8 => (new(164.0f, 1.35f, 314f), Direcao.Frente),
        9 => (new(105.0f, 1.35f, 300f), Direcao.Frente),
        10 => (new(41.0f, 1.35f, 314f), Direcao.Frente),
        11 => (new(70.0f, 1.35f, 70f), Direcao.TrasD),

        12 => (new(-314.0f, 1.35f, -289.0f), Direcao.Direita),
        13 => (new(-300.0f, 1.35f, -228.0f), Direcao.Direita),
        14 => (new(-314.0f, 1.35f, -164.0f), Direcao.Direita),
        15 => (new(-300.0f, 1.35f, -105.0f), Direcao.Direita),
        16 => (new(-314.0f, 1.35f, -41.0f), Direcao.Direita),
        17 => (new(-289.0f, 1.35f, -314f), Direcao.Tras),
        18 => (new(-228.0f, 1.35f, -300f), Direcao.Tras),
        19 => (new(-164.0f, 1.35f, -314f), Direcao.Tras),
        20 => (new(-105.0f, 1.35f, -300f), Direcao.Tras),
        21 => (new(-41.0f, 1.35f, -314f), Direcao.Tras),
        22 => (new(-70.0f, 1.35f, -70f), Direcao.FrenteE),

        23 => (new(-310.0f, 1.35f, 310.0f), Direcao.FrenteD),
        24 => (new(-270.0f, 1.35f, 230.0f), Direcao.Direita),
        25 => (new(-310.0f, 1.35f, 160.0f), Direcao.Direita),
        26 => (new(-270.0f, 1.35f, 90.0f), Direcao.Direita),
        27 => (new(-310.0f, 1.35f, 20.0f), Direcao.Direita),
        28 => (new(-230.0f, 1.35f, 270.0f), Direcao.Frente),
        29 => (new(-160.0f, 1.35f, 310.0f), Direcao.Frente),
        30 => (new(-90.0f, 1.35f, 270.0f), Direcao.Frente),
        31 => (new(-20.0f, 1.35f, 310.0f), Direcao.Frente),
        32 => (new(-235.0f, 1.35f, 125.0f), Direcao.Direita),
        33 => (new(-125.0f, 1.35f, 235.0f), Direcao.Frente),

        34 => (new(303.0f, 1.35f, -310.0f), Direcao.Tras),
        35 => (new(274.0f, 1.35f, -10.0f), Direcao.Frente),
        36 => (new(245.0f, 1.35f, -310.0f), Direcao.Tras),
        37 => (new(216.0f, 1.35f, -10.0f), Direcao.Frente),
        38 => (new(187.0f, 1.35f, -310.0f), Direcao.Tras),
        39 => (new(158.0f, 1.35f, -10.0f), Direcao.Frente),
        40 => (new(129.0f, 1.35f, -310.0f), Direcao.Tras),
        41 => (new(100.0f, 1.35f, -10.0f), Direcao.Frente),
        42 => (new(71.0f, 1.35f, -310.0f), Direcao.Tras),
        43 => (new(42.0f, 1.35f, -10.0f), Direcao.Frente),
        44 => (new(13.0f, 1.35f, -310.0f), Direcao.Tras),

        _ => (new(0f, 1.35f, 0f), Direcao.Frente)
    };
    
    static string HashSenha(string senha, string nome)
    {
        byte[] bytes = Encoding.UTF8.GetBytes($"{nome.ToLowerInvariant()}:{senha}");
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
    static (bool sucesso, string retorno, int ID) EnviarLoginTCP(string ip, int porta,string comando, string nome, string senha)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(senha))
            {
                return (false, "Preencha nome e senha.", 0);
            }
            using TcpClient client = new();
            if (!client.ConnectAsync(ip, porta).Wait(3000))
            {
                return (false, "Servidor offline ou sem resposta.",0);
            }

            using NetworkStream stream = client.GetStream();
            byte[] dados_envio = Encoding.UTF8.GetBytes($"{comando}:{nome}:{HashSenha(senha,nome)}");
            stream.Write(dados_envio, 0, dados_envio.Length);

            byte[] buffer = new byte[1024];
            int bytes_lidos = stream.Read(buffer, 0, buffer.Length);
            string resposta = Encoding.UTF8.GetString(buffer, 0, bytes_lidos).Trim();

            if (resposta == "REGISTER_OK")
            {
                return (true, "", 0);
            }
            
            if (resposta.StartsWith("LOGIN_OK:"))
            {
                string[] partes = resposta.Substring(resposta.IndexOf(':') + 1).Split('|');

                if (partes.Length == 2 && int.TryParse(partes[1], out int playerId))
                {
                    return (true, partes[0], playerId);
                }

            }
            string erro_entendivel = resposta switch
            {
                "REGISTER_EXISTE" => "Esse nome de usuário já existe.",
                "REGISTER_INVALIDO" or "LOGIN_INVALIDO" => "Nome (máx 20) ou senha inválidos.",
                "LOGIN_NEGADO" => "Usuário ou senha incorretos.",
                _ => resposta
            };

            return (false, erro_entendivel,0);
        }
        catch (Exception ex)
        {
            return (false, $"Erro de conexão: {ex.Message}",0);
        }
    }
}