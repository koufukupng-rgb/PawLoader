using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PawLoader
{
    /// <summary>
    /// Cliente MQTT 3.1.1 bem pequeno (só QoS 0), usado pela sala do PawLoader.
    /// Roda numa thread própria; as mensagens recebidas ficam numa fila que o jogo lê no Update.
    /// Não tem nada a ver com a rede do Bongo Cat.
    /// </summary>
    internal class Mqtt
    {
        public struct Msg { public string Topico; public byte[] Dados; }

        readonly string[] _servidores;
        readonly string _clienteId, _assinar, _testamentoTopico;
        readonly object _travaEnvio = new object();
        readonly Queue<Msg> _recebidas = new Queue<Msg>();
        readonly Queue<Action> _aoConectar = new Queue<Action>();
        Thread _thread;
        TcpClient _tcp;
        Stream _s;
        volatile bool _parar;
        volatile bool _conectado;
        public volatile string Servidor = "";
        public volatile string UltimoErro = "";
        int _indice;

        public bool Conectado { get { return _conectado; } }
        /// <summary>Muda toda vez que (re)conecta: serve pra republicar o estado.</summary>
        public volatile int Conexoes;

        public Mqtt(string[] servidores, string clienteId, string assinar, string testamentoTopico)
        {
            _servidores = servidores;
            _clienteId = clienteId;
            _assinar = assinar;
            _testamentoTopico = testamentoTopico;
        }

        public void Iniciar()
        {
            _thread = new Thread(Rodar);
            _thread.IsBackground = true;
            _thread.Name = "PawLoader sala";
            _thread.Start();
        }

        public void Parar()
        {
            _parar = true;
            try
            {
                if (_conectado)
                {
                    // apaga o estado guardado no servidor e sai bonito
                    Publicar(_testamentoTopico, new byte[0], true);
                    lock (_travaEnvio) { _s.Write(new byte[] { 0xE0, 0 }, 0, 2); _s.Flush(); }
                }
            }
            catch { }
            Fechar();
        }

        public bool Pegar(out Msg m)
        {
            lock (_recebidas)
            {
                if (_recebidas.Count > 0) { m = _recebidas.Dequeue(); return true; }
            }
            m = default(Msg);
            return false;
        }

        public bool Publicar(string topico, byte[] dados, bool reter)
        {
            if (!_conectado) return false;
            try
            {
                var corpo = new MemoryStream();
                EscreverTexto(corpo, topico);
                corpo.Write(dados, 0, dados.Length);
                EnviarPacote((byte)(0x30 | (reter ? 1 : 0)), corpo.ToArray());
                return true;
            }
            catch (Exception e)
            {
                UltimoErro = e.Message;
                Fechar();
                return false;
            }
        }

        void Rodar()
        {
            int espera = 1000;
            while (!_parar)
            {
                string srv = _servidores[_indice % _servidores.Length];
                try
                {
                    Conectar(srv);
                    espera = 1000;
                    Ler();
                }
                catch (Exception e)
                {
                    if (!_parar) UltimoErro = srv + ": " + e.Message;
                }
                Fechar();
                if (_parar) break;
                _indice++;
                // tenta o próximo servidor; depois de dar a volta, espera mais
                if (_indice % _servidores.Length == 0) { Thread.Sleep(espera); espera = Math.Min(espera * 2, 30000); }
                else Thread.Sleep(300);
            }
        }

        void Conectar(string srv)
        {
            string host = srv; int porta = 1883;
            int dp = srv.LastIndexOf(':');
            if (dp > 0) { host = srv.Substring(0, dp); int.TryParse(srv.Substring(dp + 1), out porta); }
            Servidor = host;

            var tcp = new TcpClient();
            tcp.NoDelay = true;
            var ar = tcp.BeginConnect(host, porta, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(8000)) { try { tcp.Close(); } catch { } throw new IOException("timeout"); }
            tcp.EndConnect(ar);
            tcp.ReceiveTimeout = 0;
            _tcp = tcp;
            _s = tcp.GetStream();

            // CONNECT com "testamento": se a gente cair, o servidor apaga o nosso estado guardado
            var v = new MemoryStream();
            EscreverTexto(v, "MQTT");
            v.WriteByte(4);                       // versão 3.1.1
            v.WriteByte(0x02 | 0x04 | 0x20);      // clean session + will + will retain
            v.WriteByte(0); v.WriteByte(30);      // keepalive 30 s
            EscreverTexto(v, _clienteId);
            EscreverTexto(v, _testamentoTopico);
            v.WriteByte(0); v.WriteByte(0);       // mensagem vazia (apaga o retido)
            EnviarPacote(0x10, v.ToArray());

            byte tipo; byte[] corpo;
            _tcp.ReceiveTimeout = 10000;
            LerPacote(out tipo, out corpo);
            if ((tipo & 0xF0) != 0x20 || corpo.Length < 2 || corpo[1] != 0) throw new IOException("servidor recusou (" + (corpo.Length > 1 ? corpo[1] : 255) + ")");

            // SUBSCRIBE
            var sub = new MemoryStream();
            sub.WriteByte(0); sub.WriteByte(1);
            EscreverTexto(sub, _assinar);
            sub.WriteByte(0);
            EnviarPacote(0x82, sub.ToArray());

            _tcp.ReceiveTimeout = 45000;
            _conectado = true;
            Conexoes++;
            UltimoErro = "";
        }

        void Ler()
        {
            var ping = new Thread(() =>
            {
                while (_conectado && !_parar)
                {
                    for (int i = 0; i < 200 && _conectado && !_parar; i++) Thread.Sleep(100);
                    if (!_conectado || _parar) break;
                    try { EnviarPacote(0xC0, new byte[0]); } catch { Fechar(); }
                }
            });
            ping.IsBackground = true;
            ping.Start();

            while (!_parar)
            {
                byte tipo; byte[] corpo;
                LerPacote(out tipo, out corpo);
                if ((tipo & 0xF0) != 0x30) continue; // só PUBLISH interessa
                int qos = (tipo >> 1) & 3;
                int tl = (corpo[0] << 8) | corpo[1];
                string topico = Encoding.UTF8.GetString(corpo, 2, tl);
                int ini = 2 + tl + (qos > 0 ? 2 : 0);
                var dados = new byte[corpo.Length - ini];
                Buffer.BlockCopy(corpo, ini, dados, 0, dados.Length);
                lock (_recebidas)
                {
                    if (_recebidas.Count < 2000) _recebidas.Enqueue(new Msg { Topico = topico, Dados = dados });
                }
            }
        }

        void Fechar()
        {
            _conectado = false;
            try { if (_tcp != null) _tcp.Close(); } catch { }
            _tcp = null;
        }

        void EnviarPacote(byte cabecalho, byte[] corpo)
        {
            var p = new MemoryStream();
            p.WriteByte(cabecalho);
            int n = corpo.Length;
            do
            {
                int b = n % 128; n /= 128;
                if (n > 0) b |= 128;
                p.WriteByte((byte)b);
            } while (n > 0);
            p.Write(corpo, 0, corpo.Length);
            var tudo = p.ToArray();
            lock (_travaEnvio)
            {
                var s = _s;
                if (s == null) throw new IOException("sem conexão");
                s.Write(tudo, 0, tudo.Length);
                s.Flush();
            }
        }

        void LerPacote(out byte tipo, out byte[] corpo)
        {
            tipo = (byte)LerByte();
            int mult = 1, n = 0, b;
            do
            {
                b = LerByte();
                n += (b & 127) * mult;
                mult *= 128;
                if (mult > 128 * 128 * 128 * 128) throw new IOException("pacote estranho");
            } while ((b & 128) != 0);
            if (n > 4 * 1024 * 1024) throw new IOException("pacote grande demais");
            corpo = new byte[n];
            int lido = 0;
            while (lido < n)
            {
                int r = _s.Read(corpo, lido, n - lido);
                if (r <= 0) throw new IOException("conexão fechada");
                lido += r;
            }
        }

        int LerByte()
        {
            int b = _s.ReadByte();
            if (b < 0) throw new IOException("conexão fechada");
            return b;
        }

        static void EscreverTexto(Stream s, string t)
        {
            var b = Encoding.UTF8.GetBytes(t);
            s.WriteByte((byte)(b.Length >> 8));
            s.WriteByte((byte)(b.Length & 255));
            s.Write(b, 0, b.Length);
        }
    }

    /// <summary>Criptografia da sala: só quem está no mesmo lobby sabe a chave.</summary>
    internal class Cofre
    {
        readonly byte[] _chaveAes, _chaveMac;

        public Cofre(string segredo)
        {
            _chaveAes = Hash("pawloader-aes|" + segredo);
            _chaveMac = Hash("pawloader-mac|" + segredo);
        }

        public static byte[] Hash(string s)
        {
            using (var h = System.Security.Cryptography.SHA256.Create())
                return h.ComputeHash(Encoding.UTF8.GetBytes(s));
        }

        public static string Hex(byte[] b, int bytes)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < bytes && i < b.Length; i++) sb.Append(b[i].ToString("x2"));
            return sb.ToString();
        }

        public byte[] Fechar(byte[] dados)
        {
            using (var aes = new System.Security.Cryptography.RijndaelManaged())
            {
                aes.BlockSize = 128; aes.KeySize = 256;
                aes.Key = _chaveAes;
                aes.GenerateIV();
                aes.Mode = System.Security.Cryptography.CipherMode.CBC;
                aes.Padding = System.Security.Cryptography.PaddingMode.PKCS7;
                byte[] cifra;
                using (var e = aes.CreateEncryptor()) cifra = e.TransformFinalBlock(dados, 0, dados.Length);
                var saida = new byte[1 + 16 + cifra.Length + 32];
                saida[0] = 1;
                Buffer.BlockCopy(aes.IV, 0, saida, 1, 16);
                Buffer.BlockCopy(cifra, 0, saida, 17, cifra.Length);
                using (var mac = new System.Security.Cryptography.HMACSHA256(_chaveMac))
                {
                    var m = mac.ComputeHash(saida, 0, 17 + cifra.Length);
                    Buffer.BlockCopy(m, 0, saida, 17 + cifra.Length, 32);
                }
                return saida;
            }
        }

        public byte[] Abrir(byte[] p)
        {
            if (p == null || p.Length < 1 + 16 + 16 + 32 || p[0] != 1) return null;
            int nc = p.Length - 1 - 16 - 32;
            using (var mac = new System.Security.Cryptography.HMACSHA256(_chaveMac))
            {
                var m = mac.ComputeHash(p, 0, 17 + nc);
                int dif = 0;
                for (int i = 0; i < 32; i++) dif |= m[i] ^ p[17 + nc + i];
                if (dif != 0) return null;
            }
            using (var aes = new System.Security.Cryptography.RijndaelManaged())
            {
                aes.BlockSize = 128; aes.KeySize = 256;
                aes.Key = _chaveAes;
                var iv = new byte[16];
                Buffer.BlockCopy(p, 1, iv, 0, 16);
                aes.IV = iv;
                aes.Mode = System.Security.Cryptography.CipherMode.CBC;
                aes.Padding = System.Security.Cryptography.PaddingMode.PKCS7;
                try { using (var d = aes.CreateDecryptor()) return d.TransformFinalBlock(p, 17, nc); }
                catch { return null; }
            }
        }
    }
}
