// Mod de exemplo: acessório personalizado (PNG seu) no gato.
// Coloque imagens .png em mods\Custom Accessory\ (a pasta é criada sozinha).
// Desenhe como os chapéus do jogo: imagem quadrada, gato no meio. Depois ajuste no menu.
// Sala com os amigos: quem está no seu lobby e tem o PawLoader vê o seu acessório no seu gato,
// e você vê o deles (Compartilhar / AoMudarAmigo). Quem não tem o PawLoader não vê nada.
// A posição fica salva POR SKIN (cada modelo de gato tem a cabeça num lugar), em posicoes.txt.
// "Mover com o mouse": arraste o acessório no gato, rodinha = tamanho, Shift+rodinha = girar.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx.Configuration;
using PawLoader;
using UnityEngine;

public class MeuAcessorio : PawMod
{
    public override string Nome { get { return "Custom Accessory"; } }
    public override string Autor { get { return "Pedro"; } }
    public override string Versao { get { return "1.2.0"; } }
    public override string Descricao
    {
        get { return Txt.L("Your own PNG on the cat. Put images in mods\\Custom Accessory. Friends with PawLoader in your lobby see it too.", "Seu PNG no gato. Coloque imagens em mods\\Custom Accessory. Amigos com PawLoader no seu lobby também veem."); }
    }

    ConfigEntry<string> _arquivo;
    ConfigEntry<float> _x, _y, _escala, _rotacao;
    ConfigEntry<bool> _naFrente;
    string[] _pngs = new string[0];
    Acessorio _acessorio;
    readonly Dictionary<string, Acessorio> _dosAmigos = new Dictionary<string, Acessorio>();
    string _posicaoEnviada;

    // posição de cada skin (a padrão vem do .cfg)
    class Pos { public float X, Y, Escala = 1f, Rotacao; public bool NaFrente = true; }
    readonly Dictionary<string, Pos> _porSkin = new Dictionary<string, Pos>();
    string _skin = "Cat";
    bool _mover;
    float _salvarEm = -1f;
    string ArquivoPosicoes { get { return Path.Combine(Pasta, "posicoes.txt"); } }

    Pos Padrao()
    {
        return new Pos { X = _x.Value, Y = _y.Value, Escala = _escala.Value, Rotacao = _rotacao.Value, NaFrente = _naFrente.Value };
    }

    /// <summary>Posição da skin atual (a padrão, se essa skin ainda não tem uma).</summary>
    Pos Atual()
    {
        Pos p;
        return _porSkin.TryGetValue(_skin, out p) ? p : Padrao();
    }

    /// <summary>Pra mudar: cria a posição desta skin (copiando a atual) e marca pra salvar.</summary>
    Pos Editar()
    {
        Pos p;
        if (!_porSkin.TryGetValue(_skin, out p)) { p = Padrao(); _porSkin[_skin] = p; }
        _salvarEm = Time.unscaledTime + 1f;
        return p;
    }

    void LerPosicoes()
    {
        _porSkin.Clear();
        if (!File.Exists(ArquivoPosicoes)) return;
        foreach (var linha in File.ReadAllLines(ArquivoPosicoes))
        {
            var c = linha.Split('|');
            if (c.Length < 6 || c[0].Trim().Length == 0 || c[0].StartsWith("#")) continue;
            _porSkin[c[0].Trim()] = new Pos { X = L(c, 1, 0), Y = L(c, 2, 0), Escala = L(c, 3, 1), Rotacao = L(c, 4, 0), NaFrente = c[5].Trim() != "0" };
        }
    }

    void SalvarPosicoes()
    {
        var l = new List<string> { "# skin|x|y|tamanho|rotacao|na frente (1/0)" };
        foreach (var par in _porSkin)
            l.Add(par.Key + "|" + F(par.Value.X) + "|" + F(par.Value.Y) + "|" + F(par.Value.Escala) + "|" + F(par.Value.Rotacao) + "|" + (par.Value.NaFrente ? "1" : "0"));
        try { File.WriteAllLines(ArquivoPosicoes, l.ToArray()); } catch (System.Exception e) { Log.LogWarning(e.Message); }
    }

    public override void AoCarregar()
    {
        _arquivo = Config.Bind("Acessorio", "Arquivo", "coroa.png", "Nome do PNG dentro da pasta do mod.");
        _x = Config.Bind("Acessorio", "X", 0f, "");
        _y = Config.Bind("Acessorio", "Y", 0f, "");
        _escala = Config.Bind("Acessorio", "Escala", 1f, "");
        _rotacao = Config.Bind("Acessorio", "Rotacao", 0f, "");
        _naFrente = Config.Bind("Acessorio", "NaFrente", true, "true = na frente, false = atrás do gato.");
        Directory.CreateDirectory(Pasta);
        ListarPngs();
        LerPosicoes();
    }

    void ListarPngs()
    {
        var l = Imagens.ListarPngs(Pasta);
        _pngs = new string[l.Length];
        for (int i = 0; i < l.Length; i++) _pngs[i] = Path.GetFileName(l[i]);
    }

    public override void AoLigar()
    {
        if (_acessorio == null) _acessorio = Acessorio.Criar(null, "MeuAcessorio");
        _acessorio.gameObject.SetActive(true);
        _acessorio.AoMover = () =>
        {
            // o mouse mexeu: guarda na posição desta skin
            var p = Editar();
            p.X = _acessorio.Deslocamento.x; p.Y = _acessorio.Deslocamento.y;
            p.Escala = _acessorio.Escala; p.Rotacao = _acessorio.Rotacao;
        };
        TrocarImagem();
    }

    public override void AoDesligar()
    {
        if (_acessorio != null) { _acessorio.PodeArrastar = false; _acessorio.gameObject.SetActive(false); }
        _mover = false;
        if (_salvarEm > 0) { _salvarEm = -1f; SalvarPosicoes(); }
        foreach (var a in _dosAmigos.Values) if (a != null) a.Remover();
        _dosAmigos.Clear();
        _posicaoEnviada = null;
    }

    void TrocarImagem()
    {
        if (_acessorio != null) _acessorio.Imagem = CarregarImagem(_arquivo.Value);
        // manda a imagem pros amigos da sala (até 512 KB)
        CompartilharImagem("img", File.Exists(Path.Combine(Pasta, _arquivo.Value)) ? _arquivo.Value : null);
    }

    static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
    static float L(string[] p, int i, float padrao)
    {
        float v;
        return p.Length > i && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : padrao;
    }

    // ---- sala: acessório dos amigos, no gato deles, na sua tela ----
    public override void AoMudarAmigo(Amigo amigo)
    {
        Acessorio a;
        _dosAmigos.TryGetValue(amigo.Id, out a);
        string pos = DoAmigo(amigo, "pos");
        if (amigo.Gato == null || pos == null)
        {
            if (a != null) a.Visivel = false;
            return;
        }
        if (a == null) // o gato do amigo pode ter sido recriado: cria de novo
        {
            a = Acessorio.Criar(null, "Amigo_" + amigo.Id, amigo.Gato);
            _dosAmigos[amigo.Id] = a;
        }
        var p = pos.Split(';');
        a.Gato = amigo.Gato;
        a.Imagem = ImagemDoAmigo(amigo, "img"); // pode chegar depois: aí este método roda de novo
        a.Deslocamento = new Vector2(L(p, 0, 0), L(p, 1, 0));
        a.Escala = Mathf.Clamp(L(p, 2, 1), 0.1f, 5f);
        a.Rotacao = L(p, 3, 0);
        a.NaFrente = L(p, 4, 1) > 0.5f;
        a.Visivel = true;
    }

    public override void AoSairAmigo(Amigo amigo)
    {
        Acessorio a;
        if (_dosAmigos.TryGetValue(amigo.Id, out a) && a != null) a.Remover();
        _dosAmigos.Remove(amigo.Id);
    }

    void Update()
    {
        if (_acessorio == null) return;
        string skin = Jogo.Skin(Jogo.Gato);
        if (skin != null) _skin = skin;
        if (_salvarEm > 0 && Time.unscaledTime > _salvarEm) { _salvarEm = -1f; SalvarPosicoes(); }

        var p = Atual();
        _acessorio.Deslocamento = new Vector2(p.X, p.Y);
        _acessorio.Escala = p.Escala;
        _acessorio.Rotacao = p.Rotacao;
        _acessorio.NaFrente = p.NaFrente;
        // pra arrastar, ele precisa estar na frente do gato
        _acessorio.PodeArrastar = _mover && p.NaFrente;

        // posição vai junto pra sala (só manda quando muda)
        string pos = F(p.X) + ";" + F(p.Y) + ";" + F(p.Escala) + ";" + F(p.Rotacao) + ";" + (p.NaFrente ? "1" : "0");
        if (pos != _posicaoEnviada) { _posicaoEnviada = pos; Compartilhar("pos", pos); }
    }

    public override void CriarOpcoes(Opcoes o)
    {
        if (_pngs.Length == 0)
            o.Texto(Txt.L("No PNG found. Put images in: ", "Nenhum PNG. Coloque imagens em: ") + Pasta);
        else
            o.Escolha(Txt.L("Image", "Imagem"), _pngs,
                () => System.Array.IndexOf(_pngs, _arquivo.Value),
                i => { _arquivo.Value = _pngs[i]; TrocarImagem(); });
        o.Chave(Txt.L("Move with the mouse (wheel = size, Shift+wheel = rotate)", "Mover com o mouse (rodinha = tamanho, Shift+rodinha = girar)"),
            () => _mover, v => _mover = v);
        var info = Ui.Novo("Skin", o.Pai).gameObject.AddComponent<UiAtualizar>();
        o.Texto("");
        var txt = o.Pai.GetChild(o.Pai.childCount - 1).GetComponent<TMPro.TextMeshProUGUI>();
        info.Acao = () =>
        {
            string t = Txt.L("Position saved for the skin: ", "Posição salva pra skin: ") + _skin + (_porSkin.ContainsKey(_skin) ? "" : Txt.L(" (using the default)", " (usando a padrão)"));
            if (txt != null && txt.text != t) txt.text = t;
        };
        o.Barra(Txt.L("Left / right", "Esquerda / direita"), -150f, 150f, () => Atual().X, v => Editar().X = v, 0);
        o.Barra(Txt.L("Down / up", "Baixo / cima"), -150f, 150f, () => Atual().Y, v => Editar().Y = v, 0);
        o.Barra(Txt.L("Size", "Tamanho"), 0.2f, 3f, () => Atual().Escala, v => Editar().Escala = v, 2);
        o.Barra(Txt.L("Rotation", "Rotação"), -180f, 180f, () => Atual().Rotacao, v => Editar().Rotacao = v, 0);
        o.Chave(Txt.L("In front of the cat", "Na frente do gato"), () => Atual().NaFrente, v => Editar().NaFrente = v);
        o.Botao(Txt.L("Reload images", "Recarregar imagens"), () =>
        {
            foreach (var p in Imagens.ListarPngs(Pasta)) Imagens.Esquecer(p);
            ListarPngs();
            TrocarImagem();
        });
        o.Botao(Txt.L("Use this position on every skin", "Usar esta posição em todas as skins"), () =>
        {
            var p = Atual();
            _x.Value = p.X; _y.Value = p.Y; _escala.Value = p.Escala; _rotacao.Value = p.Rotacao; _naFrente.Value = p.NaFrente;
            _porSkin.Clear(); SalvarPosicoes();
        });
        o.Botao(Txt.L("Reset position of this skin", "Voltar pro lugar (esta skin)"), () => { _porSkin.Remove(_skin); SalvarPosicoes(); });
    }
}
