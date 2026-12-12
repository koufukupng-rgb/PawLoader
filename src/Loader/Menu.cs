using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PawLoader
{
    /// <summary>
    /// Menu do PawLoader feito com a UI da própria Unity (uGUI + TextMeshPro).
    /// O IMGUI deste jogo vem cortado, por isso nada de GUILayout aqui.
    /// </summary>
    public class Menu : MonoBehaviour
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);

        public static Menu Instancia;
        public static bool Aberto;

        const float Largura = 280, Altura = 368;

        Canvas _canvas;
        CanvasScaler _scaler;
        RectTransform _raiz, _janela, _listaMods, _paginaMods, _paginaConfig, _paginaAmigos, _listaMembros, _toast;
        CanvasGroup _grupoJanela, _grupoToast;
        TextMeshProUGUI _subtitulo, _status, _toastTxt, _atalhoAtual, _gravarTxt;
        RectTransform _balao; CanvasGroup _grupoBalao; Image _abaModsImg, _abaConfigImg, _abaAmigosImg;
        int _aba; int _versaoMembros = -1;
        UiClique _abaMods, _abaConfig;
        bool _construido, _posicionada;
        int _tentativas;
        float _anim;

        string _aviso;
        float _avisoInicio = -100f, _avisoDur;
        float _statusAte;

        bool _pediuDesenho, _forcou, _teclaAntes, _gravando, _reconstruir;
        string _atalhoTexto;
        int[] _atalhoVk;
        readonly HashSet<int> _jaApertadas = new HashSet<int>();

        void Awake() { Instancia = this; }

        public void Avisar(string texto, float segundos = 6f)
        {
            _aviso = texto;
            _avisoDur = segundos;
            _avisoInicio = -1f; // começa quando a interface estiver pronta
        }

        // =====================================================================
        // Patches: a janela do Bongo Cat deixa o clique atravessar pra área de trabalho,
        // menos em cima da interface dele. Isso faz o menu contar como interface.
        // =====================================================================
        static Type _tw;
        static FieldInfo _forceInteractive, _osInstance;
        static MethodInfo _getMousePos;

        internal static void AplicarPatches(Harmony h)
        {
            try
            {
                _tw = AccessTools.TypeByName("BongoCat.OSSpecific.TransparentWindow");
                if (_tw == null) { Loader.L.LogWarning("TransparentWindow não encontrado; o menu pode não receber cliques."); return; }
                _forceInteractive = AccessTools.Field(_tw, "ForceInteractive");
                _osInstance = AccessTools.Field(_tw, "OSInstance");
                var m = AccessTools.Method(_tw, "MouseOnObject");
                if (m != null) h.Patch(m, postfix: new HarmonyMethod(typeof(Menu), "PosMouseOnObject"));
            }
            catch (Exception e) { Loader.L.LogError("Patch do clique: " + e); }
        }

        static void PosMouseOnObject(ref bool __result)
        {
            if (!__result && Aberto && Instancia != null && Instancia.MouseNoMenu()) __result = true;
        }

        Vector2 PosicaoMouse()
        {
            try
            {
                if (_osInstance != null)
                {
                    var os = _osInstance.GetValue(null);
                    if (os != null)
                    {
                        if (_getMousePos == null) _getMousePos = AccessTools.Method(os.GetType(), "GetMousePos");
                        if (_getMousePos != null) return (Vector2)_getMousePos.Invoke(os, null);
                    }
                }
            }
            catch { }
            return Input.mousePosition;
        }

        bool MouseNoMenu()
        {
            if (!_construido || _janela == null || !_janela.gameObject.activeSelf) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(_janela, PosicaoMouse(), null);
        }

        // =====================================================================
        // Atalho
        // =====================================================================
        static readonly Dictionary<string, int> _teclas = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "CTRL", 0x11 }, { "CONTROL", 0x11 }, { "SHIFT", 0x10 }, { "ALT", 0x12 },
            { "INSERT", 0x2D }, { "INS", 0x2D }, { "HOME", 0x24 }, { "END", 0x23 }, { "PAUSE", 0x13 },
            { "DELETE", 0x2E }, { "DEL", 0x2E }, { "PAGEUP", 0x21 }, { "PGUP", 0x21 }, { "PAGEDOWN", 0x22 }, { "PGDN", 0x22 },
        };

        static string NomeTecla(int vk)
        {
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x70 + 1);
            switch (vk)
            {
                case 0x2D: return "Insert";
                case 0x24: return "Home";
                case 0x23: return "End";
                case 0x13: return "Pause";
                case 0x2E: return "Delete";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
            }
            return null;
        }

        void LerAtalho()
        {
            string txt = Loader.Instancia.CfgAtalho.Value;
            if (string.IsNullOrEmpty(txt)) txt = "Ctrl+Shift+M";
            if (txt == _atalhoTexto) return;
            _atalhoTexto = txt;
            var lista = new List<int>();
            foreach (var parte0 in txt.Split('+'))
            {
                string p = parte0.Trim().ToUpperInvariant();
                int vk;
                if (p.Length == 0) continue;
                if (_teclas.TryGetValue(p, out vk)) lista.Add(vk);
                else if (p.Length == 1 && char.IsLetterOrDigit(p[0])) lista.Add(p[0]);
                else if (p[0] == 'F' && p.Length <= 3)
                {
                    int n;
                    if (int.TryParse(p.Substring(1), out n) && n >= 1 && n <= 24) lista.Add(0x70 + n - 1);
                }
            }
            if (lista.Count == 0) lista.AddRange(new[] { 0x11, 0x10, (int)'M' });
            _atalhoVk = lista.ToArray();
            AtualizarTextosAtalho();
        }

        static bool Apertada(int vk)
        {
            try { return (GetAsyncKeyState(vk) & 0x8000) != 0; } catch { return false; }
        }

        bool AtalhoApertado()
        {
            foreach (int vk in _atalhoVk) if (!Apertada(vk)) return false;
            return true;
        }

        void ComecarGravacao()
        {
            _gravando = true;
            _jaApertadas.Clear();
            for (int vk = 0x08; vk <= 0xFE; vk++) if (Apertada(vk)) _jaApertadas.Add(vk);
            _gravarTxt.text = Txt.L("Press the keys now... (Esc cancels)", "Aperte a combinação agora... (Esc cancela)");
        }

        void Gravar()
        {
            if (Apertada(0x1B)) { _gravando = false; _gravarTxt.text = Txt.L("Record another key", "Gravar outra tecla"); _teclaAntes = true; return; }
            for (int vk = 0x08; vk <= 0xFE; vk++)
            {
                bool ap = Apertada(vk);
                if (!ap) { _jaApertadas.Remove(vk); continue; }
                if (_jaApertadas.Contains(vk)) continue;
                _jaApertadas.Add(vk);
                string nome = NomeTecla(vk);
                if (nome == null) continue; // Ctrl/Shift/Alt sozinhos e teclas sem nome
                bool ctrl = Apertada(0x11), shift = Apertada(0x10), alt = Apertada(0x12);
                bool simples = (vk >= 0x41 && vk <= 0x5A) || (vk >= 0x30 && vk <= 0x39);
                if (simples && !ctrl && !alt && !shift)
                {
                    Status(Txt.L("A letter or number alone gets in the way when typing. Use it with Ctrl, Shift or Alt.", "Letra ou número sozinho atrapalha quem digita. Use junto com Ctrl, Shift ou Alt."), true);
                    continue;
                }
                string s = (ctrl ? "Ctrl+" : "") + (shift ? "Shift+" : "") + (alt ? "Alt+" : "") + nome;
                DefinirAtalho(s);
                _gravando = false;
                _gravarTxt.text = Txt.L("Record another key", "Gravar outra tecla");
                _teclaAntes = true; // não abre/fecha o menu na hora
                return;
            }
        }

        void DefinirAtalho(string s)
        {
            Loader.Instancia.CfgAtalho.Value = s;
            LerAtalho();
            Status(Txt.L("Hotkey is now ", "Atalho agora é ") + s + ".", false);
        }

        void AtualizarTextosAtalho()
        {
            if (_subtitulo != null) _subtitulo.text = "v" + Loader.Versao + "  |  " + _atalhoTexto + Txt.L(" opens and closes", " abre e fecha") + ResumoConflitos();
            if (_atalhoAtual != null) _atalhoAtual.text = Txt.L("Current: <b>", "Atual: <b>") + _atalhoTexto + "</b>";
        }

        int _versaoConflitos = -1;
        int _versaoTopo = -1;

        int FilhosEsperados()
        {
            return Math.Max(1, Loader.Mods.Count) + Dependencias.Lista.Count + (Atualizacao.Nova != null ? 1 : 0);
        }

        /// <summary>Cartão no topo da lista (versão nova, dependência faltando).</summary>
        RectTransform CartaoTopo(Color cor)
        {
            var card = Tema.Imagem(_listaMods, "Topo", Tema.Painel, new Color(cor.r, cor.g, cor.b, 0.18f), 6);
            card.color = new Color(cor.r, cor.g, cor.b, 0.22f);
            Ui.Coluna(card.gameObject, 8, 8, 6, 7, 4);
            return card.rectTransform;
        }

        void ConstruirTopo()
        {
            if (Atualizacao.Nova != null)
            {
                var c = CartaoTopo(CardMod.CorSelo(Compat.Verde));
                Tema.Escrever(c, "PawLoader " + Atualizacao.Nova + Txt.L(" is out", " saiu") + " <size=9>(" + Txt.L("you have ", "você tem a ") + Loader.Versao + ")</size>", Tema.Texto, 13);
                Tema.Escrever(c, Txt.L("Download the new installer, close the game and click Install / Update.", "Baixe o instalador novo, feche o jogo e clique em Instalar / Atualizar."), Tema.Pequeno, 10);
                var l = Ui.Linha(c, 6);
                Ui.Tam(Ui.Botao(l, Txt.L("Open download page", "Abrir página de download"), () => Application.OpenURL(Atualizacao.Pagina), true, 22, 10), 170);
            }
            foreach (var p in new List<Dependencias.Pendente>(Dependencias.Lista))
            {
                var dep = p;
                var c = CartaoTopo(CardMod.CorSelo(Compat.Amarelo));
                Tema.Escrever(c, dep.Mod.Nome + Txt.L(" needs ", " precisa de ") + "<b>" + dep.Nome + "</b>", Tema.Texto, 13);
                Tema.Escrever(c, Txt.L("Download from: ", "Baixar de: ") + dep.Url, Tema.Pequeno, 10);
                if (dep.Arquivo != null)
                    Tema.Escrever(c, Txt.L("Saves as: mods\\", "Salva como: mods\\") + dep.Arquivo + Txt.L("  |  Only install if you trust this site: a mod can do anything on your PC.", "  |  Só instale se confiar no site: um mod pode fazer qualquer coisa no seu PC."), Tema.Pequeno, 9);
                if (dep.Estado != null)
                {
                    var e = Tema.Escrever(c, dep.Estado, Tema.Pequeno, 10);
                    if (!dep.Baixando) e.color = CardMod.CorTexto(Compat.Vermelho);
                }
                if (!dep.Baixando)
                {
                    var l = Ui.Linha(c, 6);
                    if (dep.Arquivo != null)
                        Ui.Tam(Ui.Botao(l, Txt.L("Install", "Instalar"), () => Dependencias.Instalar(dep), true, 22, 10), 90);
                    Ui.Tam(Ui.Botao(l, Txt.L("Not now", "Agora não"), () => Dependencias.Recusar(dep), false, 22, 10), 90);
                }
            }
        }

        static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }

        /// <summary>"  |  3 ok  1 aviso  1 incompatível" com as cores.</summary>
        static string ResumoConflitos()
        {
            if (Loader.Mods.Count == 0) return "";
            int v = Conflitos.Contar(Compat.Verde), a = Conflitos.Contar(Compat.Amarelo), r = Conflitos.Contar(Compat.Vermelho);
            string s = "  |  <color=" + Hex(CardMod.CorTexto(Compat.Verde)) + ">" + v + " ok</color>";
            if (a > 0) s += "  <color=" + Hex(CardMod.CorTexto(Compat.Amarelo)) + ">" + a + Txt.L(a == 1 ? " warning" : " warnings", a == 1 ? " aviso" : " avisos") + "</color>";
            if (r > 0) s += "  <color=" + Hex(CardMod.CorTexto(Compat.Vermelho)) + ">" + r + Txt.L(" incompatible", r == 1 ? " incompatível" : " incompatíveis") + "</color>";
            return s;
        }

        // =====================================================================
        // Ciclo
        // =====================================================================
        void Update()
        {
            LerAtalho();
            if (_gravando) Gravar();
            else
            {
                bool agora = AtalhoApertado();
                if (agora && !_teclaAntes) Alternar();
                _teclaAntes = agora;
            }

            if (_reconstruir && _construido)
            {
                // idioma mudou: monta o menu de novo no mesmo lugar
                _reconstruir = false;
                Vector2 pos = _janela.anchoredPosition;
                int aba = _aba;
                Destroy(_raiz.gameObject);
                _raiz = null; _listaMods = null; _subtitulo = null; _atalhoAtual = null; _listaMembros = null; _versaoMembros = -1;
                _construido = false;
                TentarConstruir();
                if (_construido) { _janela.anchoredPosition = pos; MostrarAba(aba); _anim = Aberto ? 1f : 0f; }
            }
            if (!_construido) TentarConstruir();
            bool animando = false;
            if (_construido)
            {
                try { animando = Animar(); }
                catch (Exception e) { Ui.Erro("Menu", e); }
            }

            bool precisaDesenho = Aberto || animando;
            if (precisaDesenho != _pediuDesenho)
            {
                _pediuDesenho = precisaDesenho;
                Jogo.PedirDesenho(precisaDesenho);
            }

            // Garante o clique em cima do menu mesmo quando o jogo não está checando o mouse.
            bool quer = Aberto && (MouseNoMenu() || UiArrastar.Arrastando || UiBarra.Arrastando);
            if (_forceInteractive != null && quer != _forcou)
            {
                _forcou = quer;
                try { _forceInteractive.SetValue(null, quer); } catch { }
            }
        }

        public void Alternar()
        {
            Aberto = !Aberto;
            if (Aberto && _construido)
            {
                _janela.SetAsLastSibling();
                Tema.Ler();          // segue o tema de UI que estiver equipado agora
                RepintarTema();
            }
        }

        float EscalaBase
        {
            get
            {
                if (Tema.EscalaDoJogo > 0.2f) return Tema.EscalaDoJogo;
                return Mathf.Max(1f, Screen.height / 1080f * 2f);
            }
        }

        float EscalaAtual
        {
            get
            {
                float e = Loader.Instancia.CfgEscala.Value;
                if (e <= 0.1f) e = 1f;
                return EscalaBase * Mathf.Clamp(e, 0.4f, 3f);
            }
        }

        bool Animar()
        {
            float esc = EscalaAtual;
            if (Mathf.Abs(_scaler.scaleFactor - esc) > 0.001f) _scaler.scaleFactor = esc;

            // janela (abre com um "pulinho", como os popups do jogo)
            float alvo = Aberto ? 1f : 0f;
            _anim = Ui.Mover(_anim, alvo, Time.unscaledDeltaTime / 0.16f);
            bool visivel = _anim > 0.001f;
            if (_janela.gameObject.activeSelf != visivel) _janela.gameObject.SetActive(visivel);
            if (visivel)
            {
                float t = _anim;
                float e = Aberto ? 1f + 2.2f * Mathf.Pow(t - 1f, 3) + 1.2f * Mathf.Pow(t - 1f, 2) : t; // easeOutBack
                _grupoJanela.alpha = Mathf.Clamp01(t * 1.6f);
                float s = Mathf.LerpUnclamped(0.85f, 1f, e);
                _janela.localScale = new Vector3(s, s, 1f);
                if (!_posicionada) { _janela.anchoredPosition = Vector2.zero; _posicionada = true; }
                Prender();
            }

            // aviso de início (balão no alto da tela)
            if (_aviso != null && _avisoInicio < 0) _avisoInicio = Time.realtimeSinceStartup;
            float a = 0f;
            float idade = Time.realtimeSinceStartup - _avisoInicio;
            if (_aviso != null && idade < _avisoDur && !Aberto)
            {
                if (_toastTxt.text != _aviso) _toastTxt.text = _aviso;
                a = Mathf.Min(Mathf.Clamp01(idade / 0.25f), Mathf.Clamp01((_avisoDur - idade) / 0.5f));
            }
            bool toastVisivel = a > 0.001f;
            if (_toast.gameObject.activeSelf != toastVisivel) _toast.gameObject.SetActive(toastVisivel);
            _grupoToast.alpha = a;
            _toast.anchoredPosition = new Vector2(0, -30 + (1f - a) * 12f);

            // balão de status embaixo do menu
            float restante = _statusAte - Time.realtimeSinceStartup;
            float ab = visivel && _status.text.Length > 0 ? Mathf.Clamp01(restante / 0.4f) : 0f;
            ab = Mathf.Min(ab, Mathf.Clamp01((Time.realtimeSinceStartup - (_statusAte - 5f)) / 0.15f));
            bool balaoVisivel = ab > 0.001f;
            if (_balao.gameObject.activeSelf != balaoVisivel) _balao.gameObject.SetActive(balaoVisivel);
            _grupoBalao.alpha = ab;

            if (_listaMods != null && (_listaMods.childCount != FilhosEsperados() || _versaoTopo != Dependencias.Versao * 1000 + Atualizacao.Versao)) ReconstruirLista();
            if (_versaoConflitos != Conflitos.Versao) { _versaoConflitos = Conflitos.Versao; AtualizarTextosAtalho(); }

            return visivel && _anim < 1f || toastVisivel || balaoVisivel;
        }

        /// <summary>Não deixa a janela sair da tela.</summary>
        void Prender()
        {
            Vector2 tela = _raiz.rect.size;
            float mx = Mathf.Max(0f, (tela.x - Largura) / 2f), my = Mathf.Max(0f, (tela.y - Altura) / 2f);
            var p = _janela.anchoredPosition;
            p.x = Mathf.Clamp(p.x, -mx, mx);
            p.y = Mathf.Clamp(p.y, -my, my);
            _janela.anchoredPosition = p;
        }

        void Status(string texto, bool erro)
        {
            if (_status == null) return;
            _status.text = texto;
            _status.color = erro ? Tema.Erro : Tema.Pequeno.Cor;
            _statusAte = Time.realtimeSinceStartup + 5f;
        }

        // =====================================================================
        // Construção da interface (copiando o menu do jogo: 280 x 368)
        // =====================================================================
        void TentarConstruir()
        {
            if (Ui.Fonte == null) { _tentativas++; if (_tentativas == 600) Loader.L.LogWarning("Ainda sem fonte do TextMeshPro para o menu."); return; }
            try
            {
                Tema.Ler();
                Construir();
                _construido = true;
            }
            catch (Exception e)
            {
                Ui.Erro("Montar o menu", e);
                if (_raiz != null) Destroy(_raiz.gameObject);
                _raiz = null;
                enabled = false;
            }
        }

        void Construir()
        {
            var go = new GameObject("PawLoaderUI", typeof(RectTransform));
            go.layer = 5;
            DontDestroyOnLoad(go);
            _raiz = (RectTransform)go.transform;
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32000;
            _scaler = go.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = EscalaAtual;
            go.AddComponent<GraphicRaycaster>();

            ConstruirToast();
            ConstruirJanela();
            _janela.gameObject.SetActive(false);
            _toast.gameObject.SetActive(false);
            _balao.gameObject.SetActive(false);
            AtualizarTextosAtalho();
            MostrarAba(0);
        }

        void ConstruirToast()
        {
            var fundo = Tema.Imagem(_raiz, "Aviso", Tema.Balao, Color.white, 8);
            _toast = fundo.rectTransform;
            _toast.anchorMin = _toast.anchorMax = new Vector2(0.5f, 1f);
            _toast.pivot = new Vector2(0.5f, 1f);
            _grupoToast = fundo.gameObject.AddComponent<CanvasGroup>();
            var h = fundo.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(8, 12, 6, 6);
            h.spacing = 6;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var fit = fundo.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var ic = Ui.Novo("Icone", _toast).gameObject.AddComponent<Image>();
            ic.sprite = Ui.Icone; ic.preserveAspect = true; ic.raycastTarget = false;
            Ui.Tam(ic, 18, 18);
            // o balão do jogo é claro: texto escuro, como o "Hide Item" do inventário
            _toastTxt = Tema.Escrever(_toast, "", Tema.Pequeno, 10);
            _toastTxt.fontSharedMaterial = _toastTxt.font.material;
            _toastTxt.color = new Color(0.196f, 0.196f, 0.196f);
            _toastTxt.textWrappingMode = TextWrappingModes.NoWrap;
        }

        void ConstruirJanela()
        {
            // raiz invisível (arrasta a janela por qualquer parte que não seja botão/lista/barra)
            var raiz = Ui.Caixa(_raiz, "Janela", Cor.Nada, 0);
            raiz.raycastTarget = true;
            _janela = raiz.rectTransform;
            _janela.anchorMin = _janela.anchorMax = new Vector2(0.5f, 0.5f);
            _janela.pivot = new Vector2(0.5f, 0.5f);
            _janela.sizeDelta = new Vector2(Largura, Altura);
            _grupoJanela = raiz.gameObject.AddComponent<CanvasGroup>();
            var arr = raiz.gameObject.AddComponent<UiArrastar>();
            arr.Alvo = _janela; arr.Tela = _canvas;

            var moldura = Tema.Imagem(_janela, "Moldura", Tema.Moldura, Tema.Vermelho, 20);
            Ui.Encher(moldura.rectTransform);
            moldura.raycastTarget = true;
            var pagina = Tema.Imagem(_janela, "Pagina", Tema.Pagina, Tema.Creme, 14);
            if (Tema.Pagina.Achou) Ui.Encher(pagina.rectTransform);
            else Ui.Encher(pagina.rectTransform, 10, 10, 10, 54);

            // ---- abas (no alto, como as do jogo) ----
            _abaModsImg = Aba(43, Ui.Icone, false, () => MostrarAba(0));
            _abaAmigosImg = Aba(87, Tema.IconeAmigos.Achou ? Tema.IconeAmigos.Sprite : null, true, () => MostrarAba(1), "+");
            _abaConfigImg = Aba(131, Tema.IconeConfig.Achou ? Tema.IconeConfig.Sprite : null, true, () => MostrarAba(2));

            // ---- fechar (bolinha no canto, igual ao do jogo) ----
            var fechar = Ui.Novo("Fechar", _janela);
            fechar.anchorMin = fechar.anchorMax = new Vector2(1, 1);
            fechar.sizeDelta = new Vector2(38, 38);
            fechar.anchoredPosition = new Vector2(-20, -20);
            var ff = Tema.Imagem(fechar, "Fundo", Tema.FecharFundo, Tema.Vermelho, 19);
            Ui.Encher(ff.rectTransform);
            ff.raycastTarget = true;
            if (Tema.FecharX.Achou)
            {
                var fx = Tema.Imagem(fechar, "X", Tema.FecharX, Color.white, 0);
                Ui.Encher(fx.rectTransform, 1, 0.5f, 1, 0.5f);
            }
            else Ui.DesenharX(fechar, 14, Color.white);
            var fc = ff.gameObject.AddComponent<UiClique>();
            fc.Alvo = ff; fc.Tingir(ff.color);
            fc.AoClicar = () => { Aberto = false; };

            // ---- páginas (mesma área do conteúdo do menu do jogo: 244 x 254) ----
            _paginaMods = Pagina("PaginaMods");
            _paginaConfig = Pagina("PaginaConfig");
            _paginaAmigos = Pagina("PaginaAmigos");
            ConstruirPaginaMods();
            ConstruirPaginaAmigos();
            ConstruirPaginaConfig();

            // ---- rodapé ----
            var rodape = Ui.Linha(_janela, 6);
            rodape.anchorMin = rodape.anchorMax = new Vector2(0, 1);
            rodape.pivot = new Vector2(0.5f, 0);
            rodape.sizeDelta = new Vector2(244, 24);
            rodape.anchoredPosition = new Vector2(140, -348);
            rodape.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            Ui.Tam(Ui.Botao(rodape, Txt.L("Open mods folder", "Abrir pasta mods"), AbrirPasta, false, 24, 11), -1, 24, 1);
            Ui.Tam(Ui.Botao(rodape, Txt.L("Look for new mods", "Procurar mods novos"), ProcurarNovos, false, 24, 11), -1, 24, 1);

            // ---- balão de status (aparece embaixo do menu) ----
            var balao = Tema.Imagem(_janela, "Status", Tema.Balao, Color.white, 8);
            _balao = balao.rectTransform;
            _balao.anchorMin = _balao.anchorMax = new Vector2(0.5f, 0);
            _balao.pivot = new Vector2(0.5f, 1);
            _balao.anchoredPosition = new Vector2(0, -6);
            _grupoBalao = balao.gameObject.AddComponent<CanvasGroup>();
            var hb = balao.gameObject.AddComponent<HorizontalLayoutGroup>();
            hb.padding = new RectOffset(10, 10, 5, 5);
            hb.childControlWidth = true; hb.childControlHeight = true;
            hb.childForceExpandWidth = false; hb.childForceExpandHeight = false;
            var fb = balao.gameObject.AddComponent<ContentSizeFitter>();
            fb.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fb.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _status = Tema.Escrever(_balao, "", Tema.Pequeno, 10, TextAlignmentOptions.Center);
            _status.fontSharedMaterial = _status.font.material;
            var le = Ui.Tam(_status, -1, -1);
            le.preferredWidth = -1;
            _status.textWrappingMode = TextWrappingModes.Normal;
            var lim = _status.gameObject.AddComponent<UiAtualizar>();
            lim.Acao = () => { float w = _status.GetPreferredValues(_status.text, 9999, 0).x; le.preferredWidth = Mathf.Min(w + 2, 250); };
        }

        RectTransform Pagina(string nome)
        {
            var p = Ui.Novo(nome, _janela);
            p.anchorMin = p.anchorMax = new Vector2(0, 1);
            p.sizeDelta = new Vector2(244, 254);
            p.anchoredPosition = new Vector2(140, -191);
            return p;
        }

        Image Aba(float x, Sprite icone, bool reservaTexto, Action aoClicar, string textoReserva = "Cfg")
        {
            var img = Tema.Imagem(_janela, "Aba", Tema.Aba, Tema.Rosa, 8);
            img.raycastTarget = true;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(42, 30);
            rt.anchoredPosition = new Vector2(x, -37);
            if (icone != null)
            {
                var ic = Ui.Novo("Icone", rt).gameObject.AddComponent<Image>();
                ic.sprite = icone; ic.preserveAspect = true; ic.raycastTarget = false;
                ic.color = new Color(1, 1, 1, 0.9f);
                Ui.Encher(ic.rectTransform, 5, 5, 5, 5);
            }
            else if (reservaTexto)
            {
                var t = Tema.Escrever(rt, textoReserva, Tema.TextoBotao, 11, TextAlignmentOptions.Center);
                Ui.Encher(t.rectTransform);
            }
            var c = img.gameObject.AddComponent<UiClique>();
            c.Alvo = img; c.AoClicar = aoClicar; c.Tingir(img.color);
            return img;
        }

        void MostrarAba(int aba)
        {
            _aba = aba;
            _paginaMods.gameObject.SetActive(aba == 0);
            _paginaAmigos.gameObject.SetActive(aba == 1);
            _paginaConfig.gameObject.SetActive(aba == 2);
            PintarAba(_abaModsImg, aba == 0);
            PintarAba(_abaAmigosImg, aba == 1);
            PintarAba(_abaConfigImg, aba == 2);
        }

        static void PintarAba(Image aba, bool ativa)
        {
            Tema.Aplicar(aba, ativa ? Tema.AbaSelecionada : Tema.Aba, ativa ? Tema.Vermelho : Tema.Rosa, 8);
            var c = aba.GetComponent<UiClique>();
            if (c != null) c.Tingir(aba.color);
            // a aba escolhida fica um pouco mais alta, como no jogo
            var rt = aba.rectTransform;
            rt.sizeDelta = new Vector2(42, ativa ? 34 : 30);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, ativa ? -35 : -37);
        }

        /// <summary>Atualiza as cores quando o tema do jogo mudou.</summary>
        void RepintarTema()
        {
            if (_abaModsImg == null) return;
            PintarAba(_abaModsImg, _aba == 0);
            PintarAba(_abaAmigosImg, _aba == 1);
            PintarAba(_abaConfigImg, _aba == 2);
        }

        /// <summary>Cabeçalho igual ao do jogo: "PawLoader > Mods".</summary>
        void Cabecalho(RectTransform pagina, string categoria, bool comSubtitulo)
        {
            var t = Tema.Escrever(pagina, "PawLoader  >  " + categoria, Tema.Titulo, 14);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(-4, 18); rt.anchoredPosition = new Vector2(0, 0);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            if (comSubtitulo)
            {
                _subtitulo = Tema.Escrever(pagina, "", Tema.Pequeno, 9);
                var srt = _subtitulo.rectTransform;
                srt.anchorMin = new Vector2(0, 1); srt.anchorMax = new Vector2(1, 1); srt.pivot = new Vector2(0.5f, 1);
                srt.sizeDelta = new Vector2(-4, 12); srt.anchoredPosition = new Vector2(0, -19);
                _subtitulo.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        /// <summary>Lista com rolagem igual à do jogo. Devolve o conteúdo.</summary>
        RectTransform Rolagem(RectTransform pai, float cima, float baixo)
        {
            var area = Ui.Novo("Rolagem", pai);
            Ui.Encher(area, 0, baixo, 0, cima);
            var vista = Ui.Caixa(area, "Vista", Cor.Nada, 0);
            vista.raycastTarget = true;
            Ui.Encher(vista.rectTransform, 0, 0, 12, 0);
            vista.gameObject.AddComponent<RectMask2D>();

            var conteudo = Ui.Novo("Conteudo", vista.transform);
            conteudo.anchorMin = new Vector2(0, 1); conteudo.anchorMax = new Vector2(1, 1); conteudo.pivot = new Vector2(0.5f, 1);
            conteudo.sizeDelta = Vector2.zero; conteudo.anchoredPosition = Vector2.zero;
            Ui.Coluna(conteudo.gameObject, 0, 0, 2, 6, 6);
            conteudo.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var trilho = Tema.Imagem(area, "BarraRolagem", Tema.RolagemFundo, new Color(0, 0, 0, 0.12f), 4);
            var tr = trilho.rectTransform;
            tr.anchorMin = new Vector2(1, 0); tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(1, 0.5f);
            tr.sizeDelta = new Vector2(8, -12); tr.anchoredPosition = Vector2.zero;
            var deslizar = Ui.Novo("Area", tr);
            Ui.Encher(deslizar);
            var alca = Tema.Imagem(deslizar, "Alca", Tema.RolagemAlca, Tema.Vermelho, 4);
            alca.raycastTarget = true;
            Ui.Encher(alca.rectTransform);
            var sb = trilho.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = alca.rectTransform;
            sb.targetGraphic = alca;
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.transition = Selectable.Transition.None;
            var nav = new Navigation(); nav.mode = Navigation.Mode.None; sb.navigation = nav;

            var sr = area.gameObject.AddComponent<ScrollRect>();
            sr.content = conteudo;
            sr.viewport = vista.rectTransform;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 20f;
            sr.inertia = true;
            sr.decelerationRate = 0.1f;
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return conteudo;
        }

        // ---------------- página Mods ----------------
        void ConstruirPaginaMods()
        {
            Cabecalho(_paginaMods, "Mods", true);
            _listaMods = Rolagem(_paginaMods, 36, 0);
            ReconstruirLista();
        }

        void AbrirPasta()
        {
            try { Process.Start("explorer.exe", "\"" + Loader.PastaMods + "\""); }
            catch (Exception ex) { Status(Txt.L("Could not open the folder: ", "Não abriu a pasta: ") + ex.Message, true); }
        }

        void ProcurarNovos()
        {
            int n = Loader.Instancia.CarregarNovos();
            Conflitos.Analisar();
            Status(n == 0 ? Txt.L("No new mods in the folder.", "Nenhum mod novo na pasta.") : n == 1 ? Txt.L("1 new mod loaded!", "1 mod novo carregado!") : n + Txt.L(" new mods loaded!", " mods novos carregados!"), false);
            ReconstruirLista();
        }

        internal void ReconstruirLista()
        {
            if (_listaMods == null) return;
            for (int i = _listaMods.childCount - 1; i >= 0; i--)
            {
                var c = _listaMods.GetChild(i).gameObject;
                c.transform.SetParent(null, false);
                Destroy(c);
            }

            _versaoTopo = Dependencias.Versao * 1000 + Atualizacao.Versao;
            ConstruirTopo();

            if (Loader.Mods.Count == 0)
            {
                var vazio = Tema.Imagem(_listaMods, "Vazio", Tema.Painel, new Color(0.867f, 0.11f, 0f, 0.1f), 6);
                Ui.Coluna(vazio.gameObject, 10, 10, 12, 12, 4).childAlignment = TextAnchor.UpperCenter;
                var ic = Ui.Novo("Icone", vazio.transform).gameObject.AddComponent<Image>();
                ic.sprite = Ui.Icone; ic.preserveAspect = true; ic.raycastTarget = false;
                Ui.Tam(ic, -1, 40);
                Tema.Escrever(vazio.transform, Txt.L("No mods yet", "Nenhum mod ainda"), Tema.Texto, 13, TextAlignmentOptions.Center);
                Tema.Escrever(vazio.transform, Txt.L("Drop a .dll file into the \"mods\" folder and click \"Look for new mods\".", "Jogue um arquivo .dll na pasta \"mods\" e clique em \"Procurar mods novos\"."),
                    Tema.Pequeno, 10, TextAlignmentOptions.Center);
                return;
            }

            foreach (var info in Loader.Mods) CardMod.Criar(_listaMods, info);
        }

        // ---------------- página Amigos (sala) ----------------
        void ConstruirPaginaAmigos()
        {
            Cabecalho(_paginaAmigos, Txt.L("Friends", "Amigos"), false);
            var cont = Rolagem(_paginaAmigos, 22, 0);

            var o = Secao(cont, Txt.L("Friends room", "Sala com os amigos"));
            o.Chave(Txt.L("See and share mod effects with friends in my lobby", "Ver e mostrar efeitos de mod com os amigos do meu lobby"),
                () => Loader.Instancia.CfgSala.Value, v => Loader.Instancia.CfgSala.Value = v);
            var estado = Tema.Escrever(o.Pai, "", Tema.Pequeno, 10.5f);
            var at = estado.gameObject.AddComponent<UiAtualizar>();
            at.Acao = () => { string t = Sala.Estado; if (estado.text != t) estado.text = t; };

            o = Secao(cont, Txt.L("People in your lobby", "Quem está no seu lobby"));
            _listaMembros = (RectTransform)o.Pai;
            var sentinela = Ui.Novo("Lista", _listaMembros);
            Ui.Coluna(sentinela.gameObject, 0, 0, 0, 0, 3);
            Ui.Tam(sentinela, -1, -1);
            var lat = sentinela.gameObject.AddComponent<UiAtualizar>();
            lat.Acao = () => AtualizarMembros(sentinela);

            o.Texto(Txt.L("Someone making lag? \"Hide\" turns off their mod effects on your screen.", "Alguém fazendo lag? \"Esconder\" desliga os efeitos de mod dele na sua tela."));
            o.Chave(Txt.L("Send my custom textures (assets folder)", "Mandar minhas texturas (pasta assets)"),
                () => Loader.Instancia.CfgTexturasSala.Value, v => Loader.Instancia.CfgTexturasSala.Value = v);

            o = Secao(cont, Txt.L("How it works", "Como funciona"));
            o.Texto(Txt.L("1. Each friend installs PawLoader (the same .exe) and keeps the same mods turned on.",
                          "1. Cada amigo instala o PawLoader (o mesmo .exe) e deixa os mesmos mods ligados."));
            o.Texto(Txt.L("2. Join the same lobby in Bongo Cat's multiplayer, like always. The room connects by itself, no code needed.",
                          "2. Entrem no mesmo lobby do multiplayer do Bongo Cat, como sempre. A sala conecta sozinha, sem código."));
            o.Texto(Txt.L("3. Your accessory and effects show on your cat on their screen, and theirs on yours.",
                          "3. Seu acessório e efeitos aparecem no seu gato na tela deles, e os deles na sua."));
            o.Texto(Txt.L("Limits so nobody lags the room: images up to 512 px and 512 KB (bigger ones are shrunk before sending), 8 images per person.",
                          "Limites pra ninguém travar a sala: imagens até 512 px e 512 KB (as maiores são reduzidas antes de mandar), 8 imagens por pessoa."));
            o.Texto(Txt.L("Only people with PawLoader see it. It does not go through the game's network and never shares game items: only what the mods make.",
                          "Só quem tem PawLoader vê. Não passa pela rede do jogo e nunca compartilha itens do jogo: só o que os mods fazem."));
        }

        void AtualizarMembros(RectTransform lista)
        {
            if (_versaoMembros == Sala.VersaoMembros && lista.childCount > 0) return;
            _versaoMembros = Sala.VersaoMembros;
            for (int i = lista.childCount - 1; i >= 0; i--)
            {
                var c = lista.GetChild(i).gameObject;
                c.transform.SetParent(null, false);
                Destroy(c);
            }
            if (Sala.Membros.Count == 0)
            {
                Tema.Escrever(lista, Sala.NoLobby ? Txt.L("Just you for now.", "Só você por enquanto.") : Txt.L("You are not in a lobby.", "Você não está num lobby."), Tema.Pequeno, 10.5f);
                return;
            }
            foreach (var m in Sala.Membros)
            {
                var linha = Ui.Linha(lista, 6);
                var n = Tema.Escrever(linha, m.Nome, Tema.Texto, 11.5f);
                n.textWrappingMode = TextWrappingModes.NoWrap;
                n.overflowMode = TextOverflowModes.Ellipsis;
                Ui.Tam(n, -1, -1, 1);
                if (m.TemPawLoader || m.Escondido)
                {
                    string sid = m.SteamId; bool esc = m.Escondido;
                    var b = Ui.Botao(linha, esc ? Txt.L("Show", "Mostrar") : Txt.L("Hide", "Esconder"), () => Sala.Esconder(sid, !esc), false, 20, 10);
                    Ui.Tam(b, 70, 20);
                }
                else
                {
                    var t = Tema.Escrever(linha, Txt.L("no PawLoader", "sem PawLoader"), Tema.Pequeno, 10, TextAlignmentOptions.Right);
                    t.alpha = 0.6f;
                }
            }
        }

        // ---------------- página Configurações ----------------
        void ConstruirPaginaConfig()
        {
            Cabecalho(_paginaConfig, Txt.L("Settings", "Configurações"), false);
            var cont = Rolagem(_paginaConfig, 22, 0);

            var o = Secao(cont, "Language / Idioma");
            o.Escolha(Txt.L("Language", "Idioma"), new[] { "English", "Português" }, () => Txt.Pt ? 1 : 0,
                i => { Loader.Instancia.CfgIdioma.Value = i == 1 ? "pt" : "en"; _reconstruir = true; });

            o = Secao(cont, Txt.L("Menu hotkey", "Atalho do menu"));
            _atalhoAtual = Tema.Escrever(o.Pai, "", Tema.Texto, 11);
            for (int l = 0; l < 2; l++)
            {
                var chips = Ui.Linha(o.Pai, 4);
                chips.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
                foreach (var s in l == 0 ? new[] { "Ctrl+Shift+M", "Alt+M" } : new[] { "F10", "Insert" })
                {
                    string atalho = s;
                    Ui.Tam(Ui.Botao(chips, atalho, () => DefinirAtalho(atalho), false, 20, 10), -1, 20, 1);
                }
            }
            var gravar = Ui.Botao(o.Pai, Txt.L("Record another key", "Gravar outra tecla"), null, false, 22, 11);
            _gravarTxt = gravar.Rotulo;
            gravar.AoClicar = () => { if (_gravando) { _gravando = false; _gravarTxt.text = Txt.L("Record another key", "Gravar outra tecla"); } else ComecarGravacao(); };

            o = Secao(cont, Txt.L("Menu size", "Tamanho do menu"));
            o.Barra(Txt.L("Size", "Tamanho"), 0.5f, 2f, () => { float e = Loader.Instancia.CfgEscala.Value; return e <= 0.1f ? 1f : e; },
                v => Loader.Instancia.CfgEscala.Value = v, 2);
            var barra = o.Pai.GetComponentsInChildren<UiBarra>(true);
            if (barra.Length > 0) barra[barra.Length - 1].Formatar = v => Mathf.RoundToInt(v * 100) + "%";
            o.Botao(Txt.L("Same as the game menu", "Igual ao menu do jogo"), () => Loader.Instancia.CfgEscala.Value = 1f);

            o = Secao(cont, Txt.L("Custom textures", "Texturas personalizadas"));
            o.Texto(Txt.L("Put a PNG with the same name as a game image in the \"assets\" folder and it replaces it, only on your screen. The default cat is CatLeft, CatLeftPunch, CatRight and CatRightPunch.",
                          "Coloque um PNG com o mesmo nome de uma imagem do jogo na pasta \"assets\" e ele troca ela, só na sua tela. O gato padrão é CatLeft, CatLeftPunch, CatRight e CatRightPunch."));
            var tq = Tema.Escrever(o.Pai, "", Tema.Pequeno, 10.5f);
            var tqa = tq.gameObject.AddComponent<UiAtualizar>();
            tqa.Acao = () =>
            {
                string t = Txt.L("Custom images in use: ", "Imagens trocadas: ") + Texturas.Quantas;
                if (Texturas.ProgressoExportar != null) t += "\n" + Txt.L("Export: ", "Exportar: ") + Texturas.ProgressoExportar;
                if (tq.text != t) tq.text = t;
            };
            o.Botao(Txt.L("Open assets folder", "Abrir pasta assets"), () =>
            {
                try { Process.Start("explorer.exe", "\"" + Texturas.Pasta + "\""); }
                catch (Exception ex) { Status(ex.Message, true); }
            });
            o.Botao(Txt.L("Export game textures (names + PNGs)", "Exportar texturas do jogo (nomes + PNGs)"), () =>
            {
                Texturas.Exportar(this);
                Status(Txt.L("Exporting to assets\\_game_textures...", "Exportando pra assets\\_game_textures..."), false);
            });
            o.Botao(Txt.L("Reload textures now", "Recarregar texturas agora"), () => { Texturas.Recarregar(); Status(Txt.L("Textures reloaded.", "Texturas recarregadas."), false); });

            o = Secao(cont, Txt.L("General", "Geral"));
            o.Chave(Txt.L("Notice when the game starts", "Aviso quando o jogo abre"), () => Loader.Instancia.CfgAviso.Value, v => Loader.Instancia.CfgAviso.Value = v);

            o = Secao(cont, Txt.L("About", "Sobre"));
            o.Texto("PawLoader " + Loader.Versao + Txt.L(", mod loader for Bongo Cat.", ", carregador de mods do Bongo Cat."));
            o.Texto(Txt.L("Mods live in: ", "Mods ficam em: ") + Loader.PastaMods);
            o.Texto(Txt.L("To make your own, open the CriarMod folder and read the LEIA file.", "Pra criar o seu, abra a pasta CriarMod e siga o LEIA."));
        }

        static Opcoes Secao(Transform pai, string titulo)
        {
            var card = Tema.Imagem(pai, "Secao", Tema.Painel, new Color(0.867f, 0.11f, 0f, 0.1f), 6);
            Ui.Coluna(card.gameObject, 8, 8, 6, 8, 5);
            Tema.Escrever(card.transform, titulo, Tema.Texto, 13);
            return new Opcoes(card.transform, "PawLoader");
        }
    }

    /// <summary>Um mod na lista, no formato das linhas de configuração do jogo.</summary>
    public class CardMod : MonoBehaviour
    {
        InfoMod _info;
        TextMeshProUGUI _erro, _txtOpcoes, _selo, _motivos;
        Image _fundoSelo;
        int _versaoConflitos = -1;
        GameObject _botaoOpcoes, _area;
        CanvasGroup _grupo;
        bool _temOpcoes, _montadas;

        internal static void Criar(Transform pai, InfoMod info)
        {
            var card = Tema.Imagem(pai, "Mod", Tema.Painel, new Color(0.867f, 0.11f, 0f, 0.1f), 6);
            Ui.Coluna(card.gameObject, 6, 6, 5, 6, 3);
            var c = card.gameObject.AddComponent<CardMod>();
            c._info = info;
            c._grupo = card.gameObject.AddComponent<CanvasGroup>();

            var linha = Ui.Linha(card.transform, 6);
            if (info.Componente != null)
                UiChave.Criar(linha, () => info.Ligado, v => Loader.Ligar(info, v), 22);
            string versao = string.IsNullOrEmpty(info.Versao) ? "" : " <size=9>v" + info.Versao + "</size>";
            var nome = Tema.Escrever(linha, info.Nome + versao, Tema.Texto, 13);
            Ui.Tam(nome, -1, -1, 1);

            // selo de compatibilidade: verde / amarelo / vermelho
            c._fundoSelo = Ui.Caixa(linha, "Compat", CorSelo(info.Compat), 7);
            var hs = c._fundoSelo.gameObject.AddComponent<HorizontalLayoutGroup>();
            hs.padding = new RectOffset(7, 7, 2, 2);
            hs.childControlWidth = true; hs.childControlHeight = true;
            hs.childForceExpandWidth = false; hs.childForceExpandHeight = false;
            hs.childAlignment = TextAnchor.MiddleCenter;
            c._selo = Ui.Texto(c._fundoSelo.transform, "", 9, Color.white, true, TextAlignmentOptions.Center);
            c._selo.textWrappingMode = TextWrappingModes.NoWrap;

            Tema.Escrever(card.transform, Txt.L("by ", "por ") + info.Autor + "  |  " + System.IO.Path.GetFileName(info.Arquivo), Tema.Pequeno, 9);
            if (!string.IsNullOrEmpty(info.Descricao)) Tema.Escrever(card.transform, info.Descricao, Tema.Pequeno, 10);
            c._motivos = Tema.Escrever(card.transform, "", Tema.Pequeno, 10);
            c._motivos.gameObject.SetActive(false);
            c.PintarCompat();
            c._erro = Tema.Escrever(card.transform, "", Tema.Pequeno, 10);
            c._erro.color = Tema.Erro;
            c._erro.gameObject.SetActive(false);

            c._temOpcoes = info.Mod != null && TemOpcoes(info.Mod);
            if (c._temOpcoes)
            {
                var b = Ui.Botao(card.transform, Txt.L("Options", "Opções"), () => { info.AbrirOpcoes = !info.AbrirOpcoes; }, false, 20, 10);
                c._botaoOpcoes = b.gameObject;
                c._txtOpcoes = b.Rotulo;
                var area = Ui.Novo("Opcoes", card.transform);
                Ui.Coluna(area.gameObject, 2, 2, 4, 2, 5);
                var linhaP = Tema.Imagem(area, "Pontilhado", Tema.Pontilhado, new Color(1, 1, 1, 0.3f), 0);
                linhaP.type = Image.Type.Tiled;
                Ui.Tam(linhaP, -1, 2);
                c._area = area.gameObject;
                c._area.SetActive(false);
            }
        }

        internal static Color CorSelo(Compat c)
        {
            switch (c)
            {
                case Compat.Vermelho: return new Color(0.80f, 0.25f, 0.22f);
                case Compat.Amarelo: return new Color(0.93f, 0.66f, 0.12f);
                default: return new Color(0.30f, 0.65f, 0.32f);
            }
        }

        /// <summary>Versão mais escura, pra ler bem em cima do fundo claro do menu.</summary>
        internal static Color CorTexto(Compat c)
        {
            switch (c)
            {
                case Compat.Vermelho: return new Color(0.75f, 0.18f, 0.15f);
                case Compat.Amarelo: return new Color(0.72f, 0.47f, 0.0f);
                default: return new Color(0.22f, 0.55f, 0.25f);
            }
        }

        void PintarCompat()
        {
            _versaoConflitos = Conflitos.Versao;
            _fundoSelo.color = CorSelo(_info.Compat);
            _selo.text = _info.Compat == Compat.Vermelho ? Txt.L("Incompatible", "Incompatível")
                       : _info.Compat == Compat.Amarelo ? Txt.L("Possible conflict", "Possível conflito")
                       : Txt.L("Compatible", "Compatível");
            bool tem = _info.Motivos != null && _info.Motivos.Count > 0;
            if (_motivos.gameObject.activeSelf != tem) _motivos.gameObject.SetActive(tem);
            if (tem)
            {
                _motivos.color = CorTexto(_info.Compat);
                _motivos.text = "- " + string.Join("\n- ", _info.Motivos.ToArray());
            }
        }

        static bool TemOpcoes(PawMod mod)
        {
            var m = mod.GetType().GetMethod("CriarOpcoes", new[] { typeof(Opcoes) });
            return m != null && m.DeclaringType != typeof(PawMod);
        }

        void Update()
        {
            // desligado fica meio apagado, como as opções desativadas do jogo
            float alvo = _info.Ligado || _info.Componente == null ? 1f : 0.6f;
            _grupo.alpha = Mathf.Lerp(_grupo.alpha, alvo, Mathf.Min(1f, Time.unscaledDeltaTime * 12f));

            if (_versaoConflitos != Conflitos.Versao) PintarCompat();

            bool temErro = _info.Erro != null;
            if (_erro.gameObject.activeSelf != temErro) _erro.gameObject.SetActive(temErro);
            if (temErro && _erro.text != _info.Erro) _erro.text = _info.Erro;

            if (!_temOpcoes) return;
            bool mostrarBotao = _info.Ligado;
            if (_botaoOpcoes.activeSelf != mostrarBotao) _botaoOpcoes.SetActive(mostrarBotao);
            bool mostrarArea = mostrarBotao && _info.AbrirOpcoes;
            if (mostrarArea && !_montadas)
            {
                _montadas = true;
                try { _info.Mod.CriarOpcoes(new Opcoes(_area.transform, _info.Nome)); }
                catch (Exception e)
                {
                    var t = Tema.Escrever(_area.transform, Txt.L("Error in options: ", "Erro nas opções: ") + Loader.Raiz(e).Message, Tema.Pequeno, 10);
                    t.color = Tema.Erro;
                    Ui.Erro(_info.Nome, e);
                }
            }
            if (_area.activeSelf != mostrarArea) _area.SetActive(mostrarArea);
            string txt = _info.AbrirOpcoes ? Txt.L("Hide options", "Esconder opções") : Txt.L("Options", "Opções");
            if (_txtOpcoes.text != txt) _txtOpcoes.text = txt;
        }
    }
}
