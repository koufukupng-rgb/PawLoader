// Mod de exemplo: deixa o gato arco-íris. Só muda a cor na SUA tela (nada vai pra Steam nem pros outros).
// Mostra as 3 coisas principais de um mod:
//   1) pegar coisas do jogo (até campos privados) -> Jogo.Campo
//   2) Harmony: rodar código seu quando uma função do jogo roda -> patch em BongoCat.Cat.Tap
//   3) opções no menu do PawLoader (Ctrl+Shift+M) -> CriarOpcoes + Config
using System.Collections.Generic;
using BepInEx.Configuration;
using PawLoader;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

public class ArcoIris : PawMod
{
    public override string Nome { get { return "Rainbow Cat"; } }
    public override string Autor { get { return "Claude"; } }
    public override string Versao { get { return "1.0.0"; } }
    public override string Descricao { get { return Txt.L("Example: the cat changes color by itself, or on every key. Only on your screen.", "Exemplo: o gato muda de cor sozinho, ou a cada tecla. Só na sua tela."); } }

    public static ArcoIris Instancia;

    ConfigEntry<float> _velocidade;
    ConfigEntry<float> _saturacao;
    ConfigEntry<bool> _soNaTecla;

    readonly List<Image> _imagens = new List<Image>();
    readonly Dictionary<Image, Color> _corOriginal = new Dictionary<Image, Color>();
    float _matiz;
    bool _pediu;

    public override void AoCarregar()
    {
        Instancia = this;
        _velocidade = Config.Bind("Cor", "Velocidade", 0.15f, "Voltas no arco-íris por segundo.");
        _saturacao = Config.Bind("Cor", "Saturacao", 0.55f, "0 = branco, 1 = cor forte.");
        _soNaTecla = Config.Bind("Cor", "SoNaTecla", false, "true = só troca de cor quando você aperta uma tecla.");
    }

    public override void AoLigar()
    {
        PatchAll();          // aplica o [HarmonyPatch] lá embaixo
        AtualizarDesenho();
    }

    public override void AoDesligar()
    {
        // o Harmony deste mod é desfeito sozinho; aqui só devolvo as cores
        foreach (var par in _corOriginal) if (par.Key != null) par.Key.color = par.Value;
        _corOriginal.Clear();
        _imagens.Clear();
        if (_pediu) { PedirDesenho(false); _pediu = false; }
    }

    void AtualizarDesenho()
    {
        // o Bongo Cat para de desenhar a tela quando está parado; pra animar sozinho a gente pede pra continuar
        bool precisa = !_soNaTecla.Value;
        if (precisa != _pediu) { PedirDesenho(precisa); _pediu = precisa; }
    }

    void PegarImagens()
    {
        _imagens.Clear();
        var gato = Jogo.Gato;
        if (gato == null) return;
        foreach (var campo in new[] { "_bodyImage", "_rightPawImage", "_rightPawPunchImage" })
        {
            var img = Jogo.Campo<Image>(gato, campo);
            if (img == null) continue;
            _imagens.Add(img);
            if (!_corOriginal.ContainsKey(img)) _corOriginal[img] = img.color;
        }
    }

    void Update()
    {
        if (!JogoPronto) return;
        if (_imagens.Count == 0) PegarImagens();
        if (!_soNaTecla.Value) _matiz += Time.unscaledDeltaTime * _velocidade.Value;
        Pintar();
    }

    void Pintar()
    {
        _matiz -= Mathf.Floor(_matiz);
        Color c = Hsv(_matiz, _saturacao.Value);
        foreach (var img in _imagens) if (img != null) img.color = c;
    }

    // matiz (0..1) e saturação -> cor (o Color.HSVToRGB vem cortado neste jogo)
    static Color Hsv(float h, float s)
    {
        h = (h - Mathf.Floor(h)) * 6f;
        int i = (int)h;
        float f = h - i, p = 1f - s, q = 1f - s * f, t = 1f - s * (1f - f);
        switch (i)
        {
            case 0: return new Color(1f, t, p);
            case 1: return new Color(q, 1f, p);
            case 2: return new Color(p, 1f, t);
            case 3: return new Color(p, q, 1f);
            case 4: return new Color(t, p, 1f);
            default: return new Color(1f, p, q);
        }
    }

    // chamado pelo patch toda vez que o gato bate
    internal void Bateu()
    {
        if (_soNaTecla.Value) _matiz += 0.08f;
    }

    public override void CriarOpcoes(Opcoes o)
    {
        o.Barra(_velocidade, 0f, 2f, Txt.L("Speed", "Velocidade"));
        o.Barra(_saturacao, 0f, 1f, Txt.L("Saturation", "Saturação"));
        o.Chave(Txt.L("Only change color when I press a key", "Só trocar de cor quando eu apertar uma tecla"),
            () => _soNaTecla.Value,
            v => { _soNaTecla.Value = v; AtualizarDesenho(); });
        o.Botao(Txt.L("Back to red", "Voltar pro vermelho"), () => { _matiz = 0f; Pintar(); });
    }
}

// Harmony: roda depois de BongoCat.Cat.Tap (a função que o jogo chama a cada tecla).
// Dá pra fazer isso com QUALQUER função de qualquer .dll do jogo.
[HarmonyPatch(typeof(BongoCat.Cat), "Tap")]
static class PatchTap
{
    static void Postfix()
    {
        if (ArcoIris.Instancia != null) ArcoIris.Instancia.Bateu();
    }
}
