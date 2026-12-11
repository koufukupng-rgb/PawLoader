using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace PawLoader
{
    /// <summary>Carrega imagens (PNG/JPG) do disco como Sprite. Guarda em cache pelo caminho.</summary>
    public static class Imagens
    {
        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Lê um PNG/JPG e devolve um Sprite (ou null se não achou). pixelsPorUnidade 100 = 1 pixel da imagem por unidade da UI.</summary>
        public static Sprite Carregar(string caminho, float pixelsPorUnidade = 100f)
        {
            if (string.IsNullOrEmpty(caminho)) return null;
            Sprite s;
            if (_cache.TryGetValue(caminho, out s) && s != null) return s;
            if (!File.Exists(caminho)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(caminho), false)) return null;
            tex.filterMode = FilterMode.Bilinear;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPorUnidade);
            s.name = Path.GetFileNameWithoutExtension(caminho);
            s.hideFlags = HideFlags.HideAndDontSave;
            _cache[caminho] = s;
            return s;
        }

        /// <summary>Esquece a imagem do cache (pra recarregar depois de editar o arquivo).</summary>
        public static void Esquecer(string caminho)
        {
            _cache.Remove(caminho);
        }

        /// <summary>Todos os .png da pasta (ordem alfabética).</summary>
        public static string[] ListarPngs(string pasta)
        {
            if (!Directory.Exists(pasta)) return new string[0];
            var l = Directory.GetFiles(pasta, "*.png");
            Array.Sort(l, StringComparer.OrdinalIgnoreCase);
            return l;
        }
    }

    /// <summary>
    /// Acessório próprio no gato principal, só na sua tela.
    /// A imagem é posta no mesmo lugar e tamanho do chapéu do jogo, então desenhe o PNG
    /// como os chapéus do jogo (quadrado, gato no meio). Depois ajuste com Deslocamento, Escala e Rotacao.
    /// Acompanha o gato sozinho (pulinho, virar, girar).
    /// </summary>
    public class Acessorio : MonoBehaviour
    {
        public Sprite Imagem;
        public Vector2 Deslocamento;
        public float Escala = 1f;
        public float Rotacao;
        public bool Visivel = true;
        /// <summary>true = na frente do chapéu; false = atrás do corpo do gato.</summary>
        public bool NaFrente = true;
        public Color Cor = Color.white;

        /// <summary>Gato onde o acessório fica. Sem mexer = o seu gato. Pra um amigo da sala: amigo.Gato.</summary>
        public BongoCat.Cat Gato { get { return _gato; } set { _gato = value; _proprio = true; } }
        BongoCat.Cat _gato;
        bool _proprio;

        Image _img;
        MonoBehaviour _gatoUsado;

        /// <summary>Cria um acessório. Ele aparece quando o gato existir e some com Remover().</summary>
        public static Acessorio Criar(Sprite imagem, string nome = "Acessorio", BongoCat.Cat gato = null)
        {
            var go = new GameObject("PawAcessorio_" + nome, typeof(RectTransform));
            go.layer = 5;
            DontDestroyOnLoad(go);
            var a = go.AddComponent<Acessorio>();
            a._img = go.AddComponent<Image>();
            a._img.raycastTarget = false;
            a._img.preserveAspect = true;
            a.Imagem = imagem;
            if (gato != null) a.Gato = gato;
            go.SetActive(true);
            return a;
        }

        public void Remover()
        {
            if (this != null) Destroy(gameObject);
        }


        void LateUpdate()
        {
            MonoBehaviour gato = _proprio ? (_gato ? _gato : null) : (MonoBehaviour)Jogo.Gato;
            if (gato == null) { if (_img.enabled) _img.enabled = false; return; }
            var chapeu = Jogo.Campo<Image>(gato, "_hatImage");
            var corpo = Jogo.Campo<Image>(gato, "_bodyImage");
            if (corpo == null) return;
            // usa a área do chapéu quando ele está no mesmo lugar do corpo; senão, a do corpo
            var ref_ = chapeu != null && chapeu.rectTransform.parent == corpo.rectTransform.parent ? chapeu : corpo;

            var rt = (RectTransform)transform;
            var r = ref_.rectTransform;
            if (_gatoUsado != gato || rt.parent != r.parent)
            {
                rt.SetParent(r.parent, false);
                _gatoUsado = gato;
            }
            // mesma área do chapéu
            rt.anchorMin = r.anchorMin; rt.anchorMax = r.anchorMax; rt.pivot = r.pivot;
            rt.sizeDelta = r.sizeDelta;
            rt.anchoredPosition = r.anchoredPosition + Deslocamento;
            rt.localScale = new Vector3(r.localScale.x * Escala, r.localScale.y * Escala, 1f);
            rt.localRotation = r.localRotation * Quaternion.Euler(0, 0, Rotacao);

            // ordem: na frente do chapéu, ou atrás do corpo
            if (NaFrente && ref_ == chapeu)
            {
                int alvo = r.GetSiblingIndex() + 1;
                if (rt.GetSiblingIndex() < alvo - 1 || rt.GetSiblingIndex() > alvo) rt.SetSiblingIndex(Mathf.Min(alvo, rt.parent.childCount - 1));
            }
            else if (NaFrente)
            {
                if (rt.GetSiblingIndex() != rt.parent.childCount - 1) rt.SetAsLastSibling();
            }
            else
            {
                int b = corpo.rectTransform.GetSiblingIndex();
                if (rt.GetSiblingIndex() > b) rt.SetSiblingIndex(b);
            }

            bool mostrar = Visivel && Imagem != null;
            if (_img.enabled != mostrar) _img.enabled = mostrar;
            if (_img.sprite != Imagem) _img.sprite = Imagem;
            _img.color = Cor;
        }
    }
}
