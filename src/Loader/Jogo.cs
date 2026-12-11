using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace PawLoader
{
    /// <summary>Atalhos pro jogo, feitos por reflexão (não quebram se o jogo mudar um pouco).</summary>
    public static class Jogo
    {
        static Type _cat, _render;
        static int _pedidosPendentes;
        static int _pedidosAtivos;

        static Type TipoCat
        {
            get { if (_cat == null) _cat = AccessTools.TypeByName("BongoCat.Cat"); return _cat; }
        }

        static Type TipoRender
        {
            get { if (_render == null) _render = AccessTools.TypeByName("BongoCat.OnDemandRenderHelper"); return _render; }
        }

        /// <summary>O gato principal (BongoCat.Cat.Instance), ou null se ainda não carregou.</summary>
        public static MonoBehaviour Gato
        {
            get
            {
                if (TipoCat == null) return null;
                var f = AccessTools.Field(TipoCat, "Instance");
                var v = f != null ? f.GetValue(null) as MonoBehaviour : null;
                return v != null ? v : null; // trata objeto Unity destruído
            }
        }

        public static bool Pronto { get { return Gato != null; } }

        /// <summary>Lê um campo (até privado) de qualquer objeto. Ex.: Jogo.Campo&lt;Image&gt;(Jogo.Gato, "_bodyImage")</summary>
        public static T Campo<T>(object alvo, string nome)
        {
            if (alvo == null) return default(T);
            return Traverse.Create(alvo).Field(nome).GetValue<T>();
        }

        /// <summary>Muda um campo (até privado) de qualquer objeto.</summary>
        public static void MudarCampo(object alvo, string nome, object valor)
        {
            if (alvo == null) return;
            Traverse.Create(alvo).Field(nome).SetValue(valor);
        }

        /// <summary>O Bongo Cat pausa o desenho da tela quando está parado (pra gastar menos PC).
        /// Mods que animam pedem pra ele continuar desenhando. Cada true precisa de um false depois.</summary>
        public static void PedirDesenho(bool ligar)
        {
            if (ligar) _pedidosPendentes++; else _pedidosPendentes--;
            Aplicar();
        }

        /// <summary>Nome da skin que o gato está usando (ex.: "Cat" pro padrão, "Alien"...). Lido do sprite do corpo.</summary>
        public static string Skin(MonoBehaviour gato)
        {
            if (gato == null) return null;
            Sprite s = null;
            try { s = Campo<Sprite>(gato, "_catNormal"); } catch { }
            if (s == null) return "Cat";
            string n = s.name;
            return n.EndsWith("Left") ? n.Substring(0, n.Length - 4) : n;
        }

        static float _ateDesenho = -1f;
        static bool _desenhoTemp;

        /// <summary>Desenha a tela por meio segundo (pra mostrar uma troca feita com o jogo parado).</summary>
        public static void PedirDesenhoPorUmTempo()
        {
            _ateDesenho = Time.unscaledTime + 0.6f;
            if (!_desenhoTemp) { _desenhoTemp = true; PedirDesenho(true); }
        }

        internal static void Aplicar()
        {
            if (_desenhoTemp && Time.unscaledTime > _ateDesenho) { _desenhoTemp = false; _pedidosPendentes--; }
            if (TipoRender == null) return;
            var inst = AccessTools.Field(TipoRender, "Instance").GetValue(null) as MonoBehaviour;
            if (inst == null) return;
            while (_pedidosAtivos < _pedidosPendentes)
            {
                Chamar(inst, "ResumeRendering");
                _pedidosAtivos++;
            }
            while (_pedidosAtivos > _pedidosPendentes && _pedidosAtivos > 0)
            {
                Chamar(inst, "TryPauseRendering");
                _pedidosAtivos--;
            }
        }

        static void Chamar(object inst, string metodo)
        {
            try
            {
                var m = AccessTools.Method(inst.GetType(), metodo);
                if (m != null) m.Invoke(inst, null);
            }
            catch (Exception e) { Debug.LogWarning("[PawLoader] " + metodo + ": " + e.Message); }
        }
    }
}
