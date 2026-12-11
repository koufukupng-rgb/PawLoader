using System;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawLoader
{
    /// <summary>
    /// Monta as opções de um mod no menu do PawLoader. Use dentro de CriarOpcoes(Opcoes o):
    ///   o.Chave(minhaConfigBool);                      // liga/desliga ligado a uma config
    ///   o.Barra("Velocidade", 0, 5, () => vel, v => vel = v);
    ///   o.Botao("Resetar", () => ...);
    ///   o.Escolha("Cor", new[] {"Rosa","Azul"}, () => i, v => i = v);
    /// Tudo que você passa é lido de novo a cada quadro, então o menu sempre mostra o valor atual.
    /// </summary>
    public class Opcoes
    {
        readonly Transform _pai;
        readonly string _dono;

        internal Opcoes(Transform pai, string dono)
        {
            _pai = pai;
            _dono = dono;
        }

        /// <summary>O objeto da interface onde as opções ficam (pra quem quiser montar coisa própria com uGUI).</summary>
        public Transform Pai { get { return _pai; } }

        public void Titulo(string texto)
        {
            Tema.Escrever(_pai, texto, Tema.Titulo, 13);
        }

        public void Texto(string texto)
        {
            Tema.Escrever(_pai, texto, Tema.Pequeno, 10.5f);
        }

        public void Espaco(float altura = 6)
        {
            Ui.Tam(Ui.Novo("Espaco", _pai), -1, altura);
        }

        // ---------------- liga/desliga ----------------
        public void Chave(string rotulo, Func<bool> ler, Action<bool> mudar)
        {
            var linha = Ui.Linha(_pai, 8);
            var chave = UiChave.Criar(linha, Proteger(ler), Proteger(mudar));
            var t = Tema.Escrever(linha, rotulo, Tema.Texto, 12);
            Ui.Tam(t, -1, -1, 1);
            // clicar no texto também marca/desmarca
            t.raycastTarget = true;
            var clique = t.gameObject.AddComponent<UiClique>();
            clique.AoClicar = () => chave.Alternar();
        }

        public void Chave(ConfigEntry<bool> cfg, string rotulo = null)
        {
            Chave(rotulo ?? cfg.Definition.Key, () => cfg.Value, v => cfg.Value = v);
        }

        // ---------------- barras ----------------
        public void Barra(string rotulo, float min, float max, Func<float> ler, Action<float> mudar, int casas = 2)
        {
            CriarBarra(rotulo, min, max, ler, mudar, casas, false);
        }

        public void Barra(ConfigEntry<float> cfg, float min, float max, string rotulo = null, int casas = 2)
        {
            Barra(rotulo ?? cfg.Definition.Key, min, max, () => cfg.Value, v => cfg.Value = v, casas);
        }

        public void Inteiro(string rotulo, int min, int max, Func<int> ler, Action<int> mudar)
        {
            var l = Proteger(ler);
            var m = Proteger(mudar);
            CriarBarra(rotulo, min, max, () => l(), v => m(Mathf.RoundToInt(v)), 0, true);
        }

        public void Inteiro(ConfigEntry<int> cfg, int min, int max, string rotulo = null)
        {
            Inteiro(rotulo ?? cfg.Definition.Key, min, max, () => cfg.Value, v => cfg.Value = v);
        }

        void CriarBarra(string rotulo, float min, float max, Func<float> ler, Action<float> mudar, int casas, bool inteiro)
        {
            var col = Ui.Novo("Barra", _pai);
            Ui.Coluna(col.gameObject, 0, 0, 0, 0, 2);
            var linha = Ui.Linha(col, 8);
            Ui.Tam(Tema.Escrever(linha, rotulo, Tema.Texto, 12), -1, -1, 1);
            var valor = Tema.Escrever(linha, "", Tema.Texto, 12, TextAlignmentOptions.Right);
            Ui.Tam(valor, 60, -1);
            var b = UiBarra.Criar(col);
            b.Min = min; b.Max = max; b.Casas = Mathf.Clamp(casas, 0, 6); b.Inteiro = inteiro;
            b.Ler = Proteger(ler); b.Mudar = Proteger(mudar); b.Valor = valor;
        }

        // ---------------- botão ----------------
        public void Botao(string rotulo, Action aoClicar)
        {
            Ui.Botao(_pai, rotulo, Proteger(aoClicar), false, 24, 12);
        }

        // ---------------- escolha ----------------
        public void Escolha(string rotulo, string[] itens, Func<int> ler, Action<int> mudar)
        {
            if (itens == null || itens.Length == 0) return;
            var l = Proteger(ler);
            var m = Proteger(mudar);
            var linha = Ui.Linha(_pai, 6);
            Ui.Tam(Tema.Escrever(linha, rotulo, Tema.Texto, 12), -1, -1, 1);
            var menos = Ui.Botao(linha, "<", null, false, 22, 12);
            Ui.Tam(menos, 22, 22);
            var caixa = Tema.Imagem(linha, "Valor", Tema.Lista, Tema.Rosa, 6);
            Ui.Tam(caixa, 92, 22);
            var valor = Tema.Escrever(caixa.transform, "", Tema.TextoBotao, 11, TextAlignmentOptions.Center);
            Ui.Encher(valor.rectTransform, 3, 0, 3, 0);
            valor.enableAutoSizing = true; valor.fontSizeMin = 7; valor.fontSizeMax = 11;
            var mais = Ui.Botao(linha, ">", null, false, 22, 12);
            Ui.Tam(mais, 22, 22);
            Func<int> atual = () => { int i = l(); return ((i % itens.Length) + itens.Length) % itens.Length; };
            menos.AoClicar = () => m((atual() - 1 + itens.Length) % itens.Length);
            mais.AoClicar = () => m((atual() + 1) % itens.Length);
            var at = valor.gameObject.AddComponent<UiAtualizar>();
            at.Acao = () => { string s = itens[atual()]; if (valor.text != s) valor.text = s; };
        }

        public void Escolha(ConfigEntry<string> cfg, string[] itens, string rotulo = null)
        {
            Escolha(rotulo ?? cfg.Definition.Key, itens,
                () => Math.Max(0, Array.IndexOf(itens, cfg.Value)),
                i => cfg.Value = itens[i]);
        }

        // ---------------- proteção ----------------
        // Um erro no mod não pode derrubar o menu: o erro vai pro log e o menu segue.
        Func<T> Proteger<T>(Func<T> f)
        {
            bool avisou = false;
            string dono = _dono;
            return () =>
            {
                try { return f(); }
                catch (Exception e)
                {
                    if (!avisou) { avisou = true; Ui.Erro(dono, e); }
                    return default(T);
                }
            };
        }

        Action<T> Proteger<T>(Action<T> a)
        {
            string dono = _dono;
            return v => { try { a(v); } catch (Exception e) { Ui.Erro(dono, e); } };
        }

        Action Proteger(Action a)
        {
            string dono = _dono;
            return () => { try { if (a != null) a(); } catch (Exception e) { Ui.Erro(dono, e); } };
        }
    }

    /// <summary>Roda uma ação a cada quadro (pra textos que acompanham um valor).</summary>
    public class UiAtualizar : MonoBehaviour
    {
        public Action Acao;
        void Update()
        {
            if (Acao == null) return;
            try { Acao(); } catch { Acao = null; }
        }
    }
}
