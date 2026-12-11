// Seu primeiro mod do Bongo Cat (PawLoader).
// 1) Mude o que quiser aqui (C# 5, o compilador que já vem no Windows).
// 2) Feche o Bongo Cat e dê dois cliques no COMPILAR.bat.
// 3) Abra o jogo: o mod aparece no menu (Ctrl+Shift+M).
// Pode referenciar QUALQUER .dll do jogo (Assembly-CSharp, UnityEngine, TextMeshPro, DOTween...).
// Combinado: só coisa visual/local. Nada de mexer em pontos, itens da Steam, ranking ou rede.
using PawLoader;
using HarmonyLib;
using UnityEngine;

public class MeuMod : PawMod
{
    public override string Nome { get { return "Meu Mod"; } }
    public override string Autor { get { return "Daniel"; } }
    public override string Versao { get { return "1.0.0"; } }
    public override string Descricao { get { return "Mostra quantas teclas você apertou desde que abriu o jogo."; } }

    public static int Teclas;

    public override void AoLigar()
    {
        PatchAll();   // liga os [HarmonyPatch] deste arquivo
        Log.LogInfo("Meu Mod ligou!");
    }

    bool _mostrar = true;

    // Opções que aparecem no menu do PawLoader, no botão "Opções" do seu mod.
    public override void CriarOpcoes(Opcoes o)
    {
        o.Texto("Teclas apertadas nesta sessão:");
        o.Chave("Mostrar o contador no canto da tela", () => _mostrar, v => _mostrar = v);
        o.Botao("Zerar o contador", () => Teclas = 0);
    }

    // OnGUI funciona, mas neste jogo só GUI.Label e GUI.Box existem (o resto vem cortado).
    void OnGUI()
    {
        if (_mostrar) GUI.Label(new Rect(20, 20, 400, 30), "Teclas nesta sessão: " + Teclas);
    }
}

// Roda depois da função Tap do gato (chamada a cada tecla).
[HarmonyPatch(typeof(BongoCat.Cat), "Tap")]
static class ContarTecla
{
    static void Postfix() { MeuMod.Teclas++; }
}
