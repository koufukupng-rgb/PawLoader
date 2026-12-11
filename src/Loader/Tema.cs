using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawLoader
{
    /// <summary>
    /// Copia o visual do menu do próprio Bongo Cat (moldura, página, abas, botões, checkbox, barra com patinha,
    /// fonte e cores). Lê dos objetos do jogo na hora, então segue o tema de UI que estiver equipado.
    /// Se alguma peça não for achada, usa um desenho parecido feito aqui.
    /// </summary>
    public static class Tema
    {
        public class Peca
        {
            public Sprite Sprite;
            public Color Cor = Color.white;
            public Image.Type Tipo = Image.Type.Sliced;
            public Material Material;
            public float Ppu = 1f;
            public bool Achou;
        }

        public class Letra
        {
            public TMP_FontAsset Fonte;
            public Material Material;
            public Color Cor;
            public FontStyles Estilo = FontStyles.Normal;
            public bool Achou;
        }

        // cores do tema "Legacy" do jogo (usadas quando não acha a peça)
        public static readonly Color Marrom = new Color(0.31f, 0.196f, 0.196f), Creme = new Color(0.94f, 0.93f, 0.918f),
            Vermelho = new Color(0.741f, 0.318f, 0.29f), Rosa = new Color(0.973f, 0.741f, 0.698f),
            Verde = new Color(0.353f, 0.8f, 0.239f), Erro = new Color(0.9f, 0.13f, 0.13f);

        public static Peca Moldura = new Peca(), Pagina = new Peca(), Aba = new Peca(), AbaSelecionada = new Peca(),
            Botao = new Peca(), Painel = new Peca(), Caixinha = new Peca(), Check = new Peca(),
            BarraFundo = new Peca(), BarraCheia = new Peca(), Pata = new Peca(),
            RolagemFundo = new Peca(), RolagemAlca = new Peca(), Pontilhado = new Peca(),
            FecharFundo = new Peca(), FecharX = new Peca(), IconeConfig = new Peca(), IconeAmigos = new Peca(), Balao = new Peca(), Lista = new Peca();

        public static Letra Texto = new Letra(), Titulo = new Letra(), TextoBotao = new Letra(), Pequeno = new Letra();

        /// <summary>Quanto o jogo aumenta a interface dele (pra o menu ficar do mesmo tamanho).</summary>
        public static float EscalaDoJogo;

        static bool _lido;
        public static bool Lido { get { return _lido; } }

        static string Caminho(Transform t, int niveis)
        {
            string s = t.name;
            var p = t.parent;
            for (int i = 1; i < niveis && p != null; i++) { s = p.name + "/" + s; p = p.parent; }
            return s;
        }

        static void Copiar(Image img, Peca p)
        {
            if (img == null || img.sprite == null) return;
            p.Sprite = img.sprite;
            p.Cor = img.color;
            p.Tipo = img.type;
            p.Material = img.material != null && img.material != Graphic.defaultGraphicMaterial ? img.material : null;
            p.Ppu = img.pixelsPerUnitMultiplier;
            p.Achou = true;
        }

        static void Copiar(TMP_Text t, Letra l)
        {
            if (t == null || t.font == null) return;
            l.Fonte = t.font;
            l.Material = t.fontSharedMaterial;
            l.Cor = t.color;
            l.Estilo = t.fontStyle;
            l.Achou = true;
        }

        /// <summary>Lê o visual atual do jogo. Chamado ao montar e toda vez que o menu abre.</summary>
        public static void Ler()
        {
            try
            {
                foreach (var img in Resources.FindObjectsOfTypeAll<Image>())
                {
                    if (img == null) continue;
                    string c3 = Caminho(img.transform, 3), c2 = Caminho(img.transform, 2);
                    switch (c3)
                    {
                        case "Menu/Background/Frame":
                            Copiar(img, Moldura);
                            try { if (img.canvas != null) EscalaDoJogo = img.canvas.scaleFactor; } catch { }
                            break;
                        case "Menu/Background/Page": Copiar(img, Pagina); break;
                        case "Menu/CloseButton/Background": Copiar(img, FecharFundo); break;
                        case "Menu/CloseButton/CloseButton": Copiar(img, FecharX); break;
                        case "Menu/TabButtons/SettingsBtn": Copiar(img, Aba); break;
                        case "TabButtons/SettingsBtn/Content": if (Caminho(img.transform, 4).StartsWith("Menu/")) Copiar(img, IconeConfig); break;
                        case "TabButtons/MultiplayerBtn/Content": if (Caminho(img.transform, 4).StartsWith("Menu/")) Copiar(img, IconeAmigos); break;
                        case "Autostart/Content/Toggle": Copiar(img, Caixinha); break;
                        case "Content/Toggle/Checkmark": if (Caminho(img.transform, 4).StartsWith("Autostart/")) Copiar(img, Check); break;
                        case "CatScale/Slider/Background": Copiar(img, BarraFundo); break;
                        case "Slider/Fill Area/Fill": if (Caminho(img.transform, 4).StartsWith("CatScale/")) Copiar(img, BarraCheia); break;
                        case "Slider/Handle Slide Area/Handle": if (Caminho(img.transform, 4).StartsWith("CatScale/")) Copiar(img, Pata); break;
                        case "ScrollBar/SlidingArea/Handle": if (Caminho(img.transform, 4).StartsWith("InventoryView/")) Copiar(img, RolagemAlca); break;
                        case "General/MainScreen/Background": Copiar(img, Lista); break;
                        case "ItemHidePopup/Background": break;
                    }
                    switch (c2)
                    {
                        case "Other/PlayTutBtn": Copiar(img, Botao); break;
                        case "General/CatScale": Copiar(img, Painel); break;
                        case "Other/Divider": Copiar(img, Pontilhado); break;
                        case "InventoryView/ScrollBar": Copiar(img, RolagemFundo); break;
                        case "ItemHidePopup/Background": Copiar(img, Balao); break;
                    }
                }

                foreach (var t in Resources.FindObjectsOfTypeAll<TextMeshProUGUI>())
                {
                    if (t == null) continue;
                    string c3 = Caminho(t.transform, 3), c2 = Caminho(t.transform, 2);
                    if (c3 == "Autostart/Content/Label") Copiar(t, Texto);
                    else if (c2 == "HeaderTxt/SettingsTxt" && !Titulo.Achou) Copiar(t, Titulo);
                    else if (c2 == "PlayTutBtn/Text (TMP)") Copiar(t, TextoBotao);
                    else if (c2 == "ShortcutsPanel/ShortCutsInfo") Copiar(t, Pequeno);
                }

                // sprites por nome, pro que não achou pelo caminho
                var porNome = new Dictionary<string, Sprite>();
                foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
                    if (s != null && !porNome.ContainsKey(s.name)) porNome[s.name] = s;
                PorNome(porNome, Moldura, "Frame");
                PorNome(porNome, Pagina, "Page");
                PorNome(porNome, Aba, "TabButtonDefault");
                PorNome(porNome, AbaSelecionada, "TabButtonSelected");
                PorNome(porNome, Botao, "SubTabButtonDefault");
                PorNome(porNome, Painel, "PanelBackground");
                PorNome(porNome, Caixinha, "ToggleBackground");
                PorNome(porNome, Check, "ToggleCheckmark");
                PorNome(porNome, BarraFundo, "SliderBackground");
                PorNome(porNome, BarraCheia, "SliderForeground");
                PorNome(porNome, Pata, "SliderPaw");
                PorNome(porNome, RolagemFundo, "ScrollbarBackground");
                PorNome(porNome, RolagemAlca, "ScrollbarHandle");
                PorNome(porNome, Pontilhado, "DottedLine");
                PorNome(porNome, FecharFundo, "CircleFill_0");
                PorNome(porNome, FecharX, "CloseButtonDefault");
                PorNome(porNome, IconeConfig, "Settings");
                PorNome(porNome, IconeAmigos, "Multiplayer");
                PorNome(porNome, Balao, "SpeechBubble");
                PorNome(porNome, Lista, "DropdownButton");
                if (!Painel.Achou || Painel.Cor == Color.white) Painel.Cor = new Color(0.867f, 0.11f, 0f, 0.1f);
                if (!Pontilhado.Achou) Pontilhado.Cor = new Color(1, 1, 1, 0.3f);
                if (!AbaSelecionada.Achou) { AbaSelecionada.Sprite = Aba.Sprite; AbaSelecionada.Achou = Aba.Achou; }

                // fontes: Montserrat do jogo (tem todos os acentos)
                TMP_FontAsset medium = null, bold = null;
                foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                {
                    if (f == null) continue;
                    if (f.name == "Montserrat-Medium SDF") medium = f;
                    else if (f.name == "Montserrat-Bold SDF") bold = f;
                }
                Completar(Texto, medium, Marrom);
                Completar(TextoBotao, medium ?? Texto.Fonte, Texto.Cor);
                Completar(Pequeno, medium ?? Texto.Fonte, Texto.Cor);
                Completar(Titulo, bold ?? Texto.Fonte, Texto.Cor);
                _lido = true;
            }
            catch (Exception e) { Ui.Erro("Ler o visual do jogo", e); }
        }

        static void PorNome(Dictionary<string, Sprite> d, Peca p, string nome)
        {
            if (p.Achou) return;
            Sprite s;
            if (d.TryGetValue(nome, out s)) { p.Sprite = s; p.Achou = true; p.Tipo = s.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple; }
        }

        static void Completar(Letra l, TMP_FontAsset f, Color cor)
        {
            if (l.Achou) return;
            l.Fonte = f ?? Ui.Fonte;
            l.Material = null;
            l.Cor = cor;
        }

        // ---------------- aplicar ----------------
        /// <summary>Cria uma imagem com a peça do jogo (ou o desenho reserva).</summary>
        public static Image Imagem(Transform pai, string nome, Peca p, Color reserva, int raioReserva)
        {
            var img = Ui.Caixa(pai, nome, reserva, raioReserva);
            Aplicar(img, p, reserva, raioReserva);
            return img;
        }

        public static void Aplicar(Image img, Peca p, Color reserva, int raioReserva)
        {
            if (p.Achou && p.Sprite != null)
            {
                img.sprite = p.Sprite;
                img.type = p.Tipo;
                img.color = p.Cor;
                img.pixelsPerUnitMultiplier = p.Ppu > 0 ? p.Ppu : 1f;
                if (p.Material != null) img.material = p.Material;
            }
            else
            {
                img.sprite = raioReserva > 0 ? Ui.Redondo(raioReserva) : null;
                img.type = Image.Type.Sliced;
                img.color = reserva;
            }
        }

        /// <summary>Texto com a fonte e o material (contorno/sombra) do jogo.</summary>
        public static TextMeshProUGUI Escrever(Transform pai, string txt, Letra l, float tam,
            TextAlignmentOptions al = TextAlignmentOptions.Left)
        {
            var t = Ui.Texto(pai, txt, tam, l.Cor, false, al);
            Estilizar(t, l);
            return t;
        }

        public static void Estilizar(TextMeshProUGUI t, Letra l)
        {
            if (l.Fonte != null) t.font = l.Fonte;
            if (l.Material != null) t.fontSharedMaterial = l.Material;
            t.color = l.Cor;
            t.fontStyle = l.Estilo;
        }
    }
}
