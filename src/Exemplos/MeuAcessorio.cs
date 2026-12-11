// Mod de exemplo: acessório personalizado (PNG seu) no gato.
// Coloque imagens .png em mods\Custom Accessory\ (a pasta é criada sozinha).
// Desenhe como os chapéus do jogo: imagem quadrada, gato no meio. Depois ajuste no menu.
// Sala com os amigos: quem está no seu lobby e tem o PawLoader vê o seu acessório no seu gato,
// e você vê o deles (Compartilhar / AoMudarAmigo). Quem não tem o PawLoader não vê nada.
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
    public override string Versao { get { return "1.1.0"; } }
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
        TrocarImagem();
    }

    public override void AoDesligar()
    {
        if (_acessorio != null) _acessorio.gameObject.SetActive(false);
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
        _acessorio.Deslocamento = new Vector2(_x.Value, _y.Value);
        _acessorio.Escala = _escala.Value;
        _acessorio.Rotacao = _rotacao.Value;
        _acessorio.NaFrente = _naFrente.Value;

        // posição vai junto pra sala (só manda quando muda)
        string pos = F(_x.Value) + ";" + F(_y.Value) + ";" + F(_escala.Value) + ";" + F(_rotacao.Value) + ";" + (_naFrente.Value ? "1" : "0");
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
        o.Barra(_x, -150f, 150f, Txt.L("Left / right", "Esquerda / direita"), 0);
        o.Barra(_y, -150f, 150f, Txt.L("Down / up", "Baixo / cima"), 0);
        o.Barra(_escala, 0.2f, 3f, Txt.L("Size", "Tamanho"), 2);
        o.Barra(_rotacao, -180f, 180f, Txt.L("Rotation", "Rotação"), 0);
        o.Chave(Txt.L("In front of the cat", "Na frente do gato"), () => _naFrente.Value, v => _naFrente.Value = v);
        o.Botao(Txt.L("Reload images", "Recarregar imagens"), () =>
        {
            foreach (var p in Imagens.ListarPngs(Pasta)) Imagens.Esquecer(p);
            ListarPngs();
            TrocarImagem();
        });
        o.Botao(Txt.L("Reset position", "Voltar pro lugar"), () => { _x.Value = 0; _y.Value = 0; _escala.Value = 1; _rotacao.Value = 0; });
    }
}
