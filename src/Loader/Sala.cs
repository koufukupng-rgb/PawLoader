using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BongoCat.Multiplayer;
using Heathen.SteamworksIntegration;
using UnityEngine;

namespace PawLoader
{
    /// <summary>
    /// Um amigo do seu lobby do Bongo Cat que também tem o PawLoader.
    /// Gato é o gato dele na SUA tela (null se ele estiver escondido ou ainda não apareceu).
    /// </summary>
    public class Amigo
    {
        public string Id { get; internal set; }
        public string Nome { get; internal set; }
        public BongoCat.Cat Gato { get; internal set; }
        internal readonly Dictionary<string, string> Valores = new Dictionary<string, string>();
        internal string SteamId;

        public override string ToString() { return Nome ?? Id; }
    }

    /// <summary>
    /// Sala do PawLoader: quem está no mesmo lobby do Bongo Cat e tem o PawLoader
    /// vê os efeitos de mod dos outros. Usa um canal próprio (MQTT público, tudo criptografado
    /// com uma chave que só quem está no lobby sabe). Nada passa pela rede do jogo, e quem
    /// não tem o PawLoader não vê nada diferente. Itens do jogo nunca são compartilhados:
    /// só o que os mods mandam com Compartilhar().
    /// </summary>
    public static class Sala
    {
        public const int ImagemMaxBytes = 512 * 1024;
        const int Pedaco = 32 * 1024;
        const string Prefixo = "pawloader1/";

        static Mqtt _mqtt;
        static Cofre _cofre;
        static string _lobby, _topicoSala, _meuId, _meuSteam;
        static int _conexoesVistas;
        static float _proximaChecagem, _ultimoEnvio = -10f;
        static bool _sujo;

        static readonly Dictionary<string, string> _meusValores = new Dictionary<string, string>();
        static readonly Dictionary<string, byte[]> _minhasImagens = new Dictionary<string, byte[]>();     // sha -> bytes
        static readonly Dictionary<string, float> _ultimoEnvioImagem = new Dictionary<string, float>();
        static readonly Dictionary<string, Amigo> _amigos = new Dictionary<string, Amigo>();
        static readonly List<Amigo> _lista = new List<Amigo>();
        static readonly Dictionary<string, Sprite> _imagens = new Dictionary<string, Sprite>();          // sha -> sprite pronta
        static readonly Dictionary<string, byte[][]> _chegando = new Dictionary<string, byte[][]>();
        static readonly Dictionary<string, float> _pedidas = new Dictionary<string, float>();
        static readonly HashSet<string> _ruins = new HashSet<string>();

        /// <summary>Quem está no lobby com você (com e sem PawLoader), pro menu.</summary>
        public struct Membro { public string Nome; public bool TemPawLoader; public string SteamId; public bool Escondido; }
        static readonly List<Membro> _membros = new List<Membro>();
        public static IList<Membro> Membros { get { return _membros; } }
        public static int VersaoMembros { get; private set; }

        /// <summary>Amigos com PawLoader no seu lobby agora.</summary>
        public static IList<Amigo> Amigos { get { return _lista; } }
        public static bool Conectada { get { return _mqtt != null && _mqtt.Conectado; } }
        public static bool NoLobby { get { return _lobby != null; } }
        public static bool Ligada { get { return Loader.Instancia != null && Loader.Instancia.CfgSala.Value; } }

        /// <summary>Texto curto pro menu.</summary>
        public static string Estado
        {
            get
            {
                if (!Ligada) return Txt.L("Turned off.", "Desligada.");
                if (_lobby == null) return Txt.L("Join a multiplayer lobby in Bongo Cat and it connects by itself.", "Entre num lobby do multiplayer do Bongo Cat que ela conecta sozinha.");
                if (_mqtt == null || !_mqtt.Conectado)
                {
                    string e = _mqtt != null ? _mqtt.UltimoErro : "";
                    return Txt.L("Connecting...", "Conectando...") + (string.IsNullOrEmpty(e) ? "" : " (" + e + ")");
                }
                int n = _lista.Count;
                return Txt.L("Connected. ", "Conectada. ") + (n == 0 ? Txt.L("No friends with PawLoader here yet.", "Nenhum amigo com PawLoader aqui ainda.")
                    : n == 1 ? Txt.L("1 friend with PawLoader.", "1 amigo com PawLoader.")
                    : n + Txt.L(" friends with PawLoader.", " amigos com PawLoader."));
            }
        }

        // ================= API usada pelo PawMod =================

        internal static void Definir(string chave, string valor)
        {
            string atual;
            bool tem = _meusValores.TryGetValue(chave, out atual);
            if (valor == null) { if (!tem) return; _meusValores.Remove(chave); }
            else
            {
                if (valor.Length > 2000) valor = valor.Substring(0, 2000);
                if (tem && atual == valor) return;
                if (!tem && _meusValores.Count >= 200) return;
                _meusValores[chave] = valor;
            }
            _sujo = true;
        }

        internal static void LimparPrefixo(string prefixo)
        {
            var tirar = new List<string>();
            foreach (var k in _meusValores.Keys) if (k.StartsWith(prefixo, StringComparison.Ordinal)) tirar.Add(k);
            foreach (var k in tirar) _meusValores.Remove(k);
            if (tirar.Count > 0) _sujo = true;
        }

        /// <summary>Guarda a imagem pra mandar a quem pedir. Devolve o valor "img:sha" ou null (com o motivo em erro).</summary>
        internal static string RegistrarImagem(string arquivo, out string erro)
        {
            erro = null;
            if (!File.Exists(arquivo)) { erro = Txt.L("File not found: ", "Arquivo não encontrado: ") + arquivo; return null; }
            var bytes = Imagens.PngParaSala(arquivo); // reduz pra 512 px / 512 KB se precisar
            if (bytes == null) { erro = Imagens.UltimoAviso ?? arquivo; return null; }
            return RegistrarBytes(bytes);
        }

        internal static string RegistrarBytes(byte[] bytes)
        {
            if (_minhasImagens.Count >= 32) _minhasImagens.Clear(); // as antigas que ninguém usa mais
            string sha = Cofre.Hex(Sha(bytes), 16);
            _minhasImagens[sha] = bytes;
            return "img:" + sha;
        }

        internal static string Valor(Amigo a, string chave)
        {
            string v;
            return a != null && a.Valores.TryGetValue(chave, out v) ? v : null;
        }

        internal static Sprite ImagemDoValor(string valor)
        {
            if (valor == null || !valor.StartsWith("img:")) return null;
            string sha = valor.Substring(4);
            Sprite s;
            if (_imagens.TryGetValue(sha, out s)) return s;
            if (!_ruins.Contains(sha) && !_pedidas.ContainsKey(sha)) Pedir(sha);
            return null;
        }

        // ================= ciclo =================

        internal static void Atualizar()
        {
            try { AtualizarDeVerdade(); }
            catch (Exception e) { Loader.L.LogError("Sala: " + e); _proximaChecagem = Time.unscaledTime + 5f; }
        }

        static void AtualizarDeVerdade()
        {
            float agora = Time.unscaledTime;
            if (agora >= _proximaChecagem)
            {
                _proximaChecagem = agora + 1f;
                ChecarLobby();
                AtualizarGatos();
            }
            if (_mqtt == null) return;

            // chegou coisa?
            Mqtt.Msg m;
            int n = 0;
            while (n++ < 200 && _mqtt.Pegar(out m)) Receber(m);

            if (!_mqtt.Conectado) return;
            if (_mqtt.Conexoes != _conexoesVistas) { _conexoesVistas = _mqtt.Conexoes; _sujo = true; _pedidas.Clear(); }
            if (_sujo && agora - _ultimoEnvio > 0.5f)
            {
                _sujo = false;
                _ultimoEnvio = agora;
                _mqtt.Publicar(_topicoSala + "s/" + _meuId, _cofre.Fechar(EmpacotarEstado()), true);
            }
            // reenvia pedidos de imagem que ainda não chegaram
            foreach (var sha in new List<string>(_pedidas.Keys))
                if (agora - _pedidas[sha] > 6f) Pedir(sha);
        }

        static void ChecarLobby()
        {
            string lobby = null, eu = null;
            if (Ligada)
            {
                try
                {
                    var atual = LobbyData.Current;
                    if (atual.IsValid) lobby = atual.SteamId.m_SteamID.ToString();
                    eu = UserData.Me.IdStr;
                }
                catch { lobby = null; }
            }
            if (lobby == _lobby && eu == _meuSteam) return;
            Sair();
            if (lobby == null || string.IsNullOrEmpty(eu)) return;

            _lobby = lobby;
            _meuSteam = eu;
            _cofre = new Cofre(lobby);
            _topicoSala = Prefixo + Cofre.Hex(Cofre.Hash("pawloader-sala|" + lobby), 12) + "/";
            _meuId = IdDe(eu);
            var r = new System.Random();
            string cid = "pawl-" + r.Next(0x10000000).ToString("x") + r.Next(0x10000).ToString("x");
            var servidores = new List<string>();
            foreach (var s in Loader.Instancia.CfgServidores.Value.Split(',', ';', ' '))
                if (s.Trim().Length > 0) servidores.Add(s.Trim());
            if (servidores.Count == 0) servidores.Add("broker.emqx.io:1883");
            _mqtt = new Mqtt(servidores.ToArray(), cid, _topicoSala + "#", _topicoSala + "s/" + _meuId);
            _conexoesVistas = 0;
            _mqtt.Iniciar();
            Loader.L.LogInfo("Sala: entrando (lobby do jogo detectado).");
        }

        static string IdDe(string steamId)
        {
            return Cofre.Hex(Cofre.Hash("pawloader-membro|" + _lobby + "|" + steamId), 8);
        }

        /// <summary>Sai da sala (saiu do lobby, desligou a sala ou o jogo vai fechar).</summary>
        internal static void Sair()
        {
            if (_mqtt != null) { var q = _mqtt; _mqtt = null; try { q.Parar(); } catch { } }
            _lobby = null; _meuSteam = null;
            _steamDoId.Clear(); _ritmo.Clear();
            foreach (var a in new List<Amigo>(_lista)) RemoverAmigo(a.Id);
            _chegando.Clear(); _pedidas.Clear();
            if (_membros.Count > 0) { _membros.Clear(); VersaoMembros++; }
        }

        // liga cada amigo ao gato dele na tela, e monta a lista do menu
        static void AtualizarGatos()
        {
            var nomes = new List<Membro>();
            var vistos = new Dictionary<string, KeyValuePair<string, BongoCat.Cat>>();
            if (_lobby != null)
            {
                try
                {
                    foreach (var par in MultiplayerLobbyReferences.GameplayInstances)
                    {
                        var inst = par.Value;
                        if (inst == null) continue;
                        string sid = par.Key.IdStr;
                        if (sid == _meuSteam) continue;
                        string nome = null;
                        try { nome = par.Key.Name; } catch { }
                        string id = IdDe(sid);
                        _steamDoId[id] = sid;
                        bool oculto = false;
                        try { oculto = inst.IsHidden; } catch { }
                        vistos[id] = new KeyValuePair<string, BongoCat.Cat>(nome, oculto ? null : inst.cat);
                        nomes.Add(new Membro { Nome = nome ?? "?", TemPawLoader = _amigos.ContainsKey(id), SteamId = sid, Escondido = Escondidos.Contains(sid) });
                    }
                }
                catch (Exception e) { Loader.L.LogWarning("Sala (gatos): " + e.Message); }
            }

            foreach (var a in _lista)
            {
                KeyValuePair<string, BongoCat.Cat> v;
                BongoCat.Cat gato = null; string nome = a.Nome;
                if (vistos.TryGetValue(a.Id, out v)) { gato = v.Value; nome = v.Key ?? nome; }
                if (gato != null && !gato) gato = null;
                bool mudou = gato != a.Gato;
                a.Gato = gato; a.Nome = nome;
                if (mudou) Avisar(a, false);
            }

            nomes.Sort((x, y) => string.Compare(x.Nome, y.Nome, StringComparison.OrdinalIgnoreCase));
            bool diferente = nomes.Count != _membros.Count;
            for (int i = 0; !diferente && i < nomes.Count; i++)
                diferente = nomes[i].Nome != _membros[i].Nome || nomes[i].TemPawLoader != _membros[i].TemPawLoader || nomes[i].Escondido != _membros[i].Escondido;
            if (diferente) { _membros.Clear(); _membros.AddRange(nomes); VersaoMembros++; }
        }

        // ================= mensagens =================

        static void Receber(Mqtt.Msg m)
        {
            if (!m.Topico.StartsWith(_topicoSala, StringComparison.Ordinal)) return;
            string resto = m.Topico.Substring(_topicoSala.Length);
            if (resto.StartsWith("s/"))
            {
                string id = resto.Substring(2);
                if (id == _meuId) return;
                if (m.Dados.Length == 0) { RemoverAmigo(id); return; }
                var d = _cofre.Abrir(m.Dados);
                if (d == null) return;
                LerEstado(id, d);
            }
            else if (resto == "m")
            {
                var d = _cofre.Abrir(m.Dados);
                if (d == null || d.Length < 1) return;
                try
                {
                    var r = new BinaryReader(new MemoryStream(d));
                    byte tipo = r.ReadByte();
                    if (tipo == 2) ReceberPedaco(r);
                    else if (tipo == 3) ReceberPedido(r.ReadString());
                }
                catch { }
            }
        }

        static byte[] EmpacotarEstado()
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write((byte)1);
            w.Write(1); // versão do formato
            w.Write(_meusValores.Count);
            foreach (var par in _meusValores) { w.Write(par.Key); w.Write(par.Value); }
            w.Flush();
            return ms.ToArray();
        }

        // anti-lag: cada amigo manda no máximo 12 atualizações a cada 5 s; passou disso, fica 15 s ignorado
        static readonly Dictionary<string, float[]> _ritmo = new Dictionary<string, float[]>();
        static bool Exagerou(string id)
        {
            float agora = Time.unscaledTime;
            float[] r;
            if (!_ritmo.TryGetValue(id, out r)) { r = new float[3]; _ritmo[id] = r; } // [início da janela, contagem, bloqueado até]
            if (agora < r[2]) return true;
            if (agora - r[0] > 5f) { r[0] = agora; r[1] = 0; }
            if (++r[1] > 12) { r[2] = agora + 15f; Loader.L.LogWarning("Sala: um amigo mandou atualizações demais, ignorando por 15 s."); return true; }
            return false;
        }

        public const int MaxImagensPorAmigo = 8;

        static void LerEstado(string id, byte[] d)
        {
            if (Escondido(id) || Exagerou(id)) return;
            var novos = new Dictionary<string, string>();
            int imgs = 0;
            try
            {
                var r = new BinaryReader(new MemoryStream(d));
                if (r.ReadByte() != 1) return;
                r.ReadInt32();
                int n = r.ReadInt32();
                if (n < 0 || n > 200) return;
                for (int i = 0; i < n; i++)
                {
                    string k = r.ReadString(), v = r.ReadString();
                    if (v.Length > 2000) v = v.Substring(0, 2000);
                    if (v.StartsWith("img:") && ++imgs > MaxImagensPorAmigo) continue; // limite de imagens por pessoa
                    novos[k] = v;
                }
            }
            catch { return; }

            Amigo a;
            if (!_amigos.TryGetValue(id, out a))
            {
                if (_amigos.Count >= 64) return;
                a = new Amigo { Id = id, Nome = "?" };
                _amigos[id] = a;
                _lista.Add(a);
                _proximaChecagem = 0f; // acha o gato dele já
            }
            a.Valores.Clear();
            foreach (var par in novos) a.Valores[par.Key] = par.Value;
            Avisar(a, false);
        }

        // ---------------- esconder amigo ----------------
        static readonly Dictionary<string, string> _steamDoId = new Dictionary<string, string>();
        static HashSet<string> _escondidos;

        static HashSet<string> Escondidos
        {
            get
            {
                if (_escondidos == null)
                {
                    _escondidos = new HashSet<string>();
                    foreach (var x in Loader.Instancia.CfgEscondidos.Value.Split(',')) if (x.Trim().Length > 0) _escondidos.Add(x.Trim());
                }
                return _escondidos;
            }
        }

        static bool Escondido(string id)
        {
            string sid;
            return _steamDoId.TryGetValue(id, out sid) && Escondidos.Contains(sid);
        }

        /// <summary>Esconde (ou mostra de novo) os efeitos de mod de alguém do lobby. Fica salvo.</summary>
        public static void Esconder(string steamId, bool esconder)
        {
            if (string.IsNullOrEmpty(steamId)) return;
            if (esconder) Escondidos.Add(steamId); else Escondidos.Remove(steamId);
            Loader.Instancia.CfgEscondidos.Value = string.Join(",", new List<string>(Escondidos).ToArray());
            if (esconder && _lobby != null) RemoverAmigo(IdDe(steamId));
            if (!esconder && _mqtt != null) Sair(); // reconecta pra receber de novo o que ele já tinha mandado
            _proximaChecagem = 0f;
        }

        static void RemoverAmigo(string id)
        {
            Amigo a;
            if (!_amigos.TryGetValue(id, out a)) return;
            _amigos.Remove(id);
            _lista.Remove(a);
            Avisar(a, true);
            a.Valores.Clear();
        }

        static void Avisar(Amigo a, bool saiu)
        {
            try { if (saiu) TexturasSala.AoSairAmigo(a); else TexturasSala.AoMudarAmigo(a); }
            catch (Exception e) { Loader.L.LogError("Sala (texturas): " + e); }
            foreach (var info in Loader.Mods)
            {
                var mod = info.Mod;
                if (mod == null || !mod._ligado || info.Erro != null) continue;
                try { if (saiu) mod.AoSairAmigo(a); else mod.AoMudarAmigo(a); }
                catch (Exception e) { Loader.L.LogError(info.Nome + " (sala): " + e); }
            }
        }

        /// <summary>Chamado quando um mod liga: entrega os amigos que já estão na sala.</summary>
        internal static void ApresentarAmigos(PawMod mod)
        {
            foreach (var a in _lista)
            {
                try { mod.AoMudarAmigo(a); }
                catch (Exception e) { Loader.L.LogError(mod.Nome + " (sala): " + e); }
            }
        }

        // ---------------- imagens ----------------

        static void Pedir(string sha)
        {
            _pedidas[sha] = Time.unscaledTime;
            if (_mqtt == null || !_mqtt.Conectado) return;
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write((byte)3); w.Write(sha); w.Flush();
            _mqtt.Publicar(_topicoSala + "m", _cofre.Fechar(ms.ToArray()), false);
        }

        static void ReceberPedido(string sha)
        {
            byte[] bytes;
            if (!_minhasImagens.TryGetValue(sha, out bytes)) return;
            float ultimo;
            if (_ultimoEnvioImagem.TryGetValue(sha, out ultimo) && Time.unscaledTime - ultimo < 3f) return;
            _ultimoEnvioImagem[sha] = Time.unscaledTime;
            int total = (bytes.Length + Pedaco - 1) / Pedaco;
            for (int i = 0; i < total; i++)
            {
                int ini = i * Pedaco, len = Math.Min(Pedaco, bytes.Length - ini);
                var ms = new MemoryStream();
                var w = new BinaryWriter(ms);
                w.Write((byte)2); w.Write(sha); w.Write(i); w.Write(total); w.Write(len); w.Write(bytes, ini, len); w.Flush();
                _mqtt.Publicar(_topicoSala + "m", _cofre.Fechar(ms.ToArray()), false);
            }
        }

        static void ReceberPedaco(BinaryReader r)
        {
            string sha = r.ReadString();
            int i = r.ReadInt32(), total = r.ReadInt32(), len = r.ReadInt32();
            if (_imagens.ContainsKey(sha) || !_pedidas.ContainsKey(sha)) return;
            if (total < 1 || total > ImagemMaxBytes / Pedaco + 1 || i < 0 || i >= total || len < 0 || len > Pedaco) return;
            byte[][] partes;
            if (!_chegando.TryGetValue(sha, out partes) || partes.Length != total) { partes = new byte[total][]; _chegando[sha] = partes; }
            partes[i] = r.ReadBytes(len);
            foreach (var p in partes) if (p == null) return;

            _chegando.Remove(sha);
            _pedidas.Remove(sha);
            var tudo = new MemoryStream();
            foreach (var p in partes) tudo.Write(p, 0, p.Length);
            var bytes = tudo.ToArray();
            if (Cofre.Hex(Sha(bytes), 16) != sha) { _ruins.Add(sha); return; }
            int pw, ph;
            // valida ANTES de abrir: só PNG, até 1024 px de lado, e no máximo 64 imagens guardadas
            if (!Imagens.TamanhoPng(bytes, out pw, out ph) || pw > 1024 || ph > 1024 || _imagens.Count >= 64) { _ruins.Add(sha); return; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            if (!ImageConversion.LoadImage(tex, bytes, false) || tex.width > 1024 || tex.height > 1024)
            {
                UnityEngine.Object.Destroy(tex);
                _ruins.Add(sha);
                return;
            }
            tex.filterMode = FilterMode.Bilinear;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.HideAndDontSave;
            s.name = "sala_" + sha;
            _imagens[sha] = s;
            // avisa quem usa essa imagem
            foreach (var a in _lista)
                foreach (var v in a.Valores.Values)
                    if (v == "img:" + sha) { Avisar(a, false); break; }
        }

        static byte[] Sha(byte[] b)
        {
            using (var h = System.Security.Cryptography.SHA256.Create()) return h.ComputeHash(b);
        }
    }
}
