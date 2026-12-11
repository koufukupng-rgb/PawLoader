using System;
using System.IO;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace PawLoader
{
    /// <summary>
    /// Base de todo mod do PawLoader (Bongo Cat). Herde dessa classe, compile num .dll e jogue na pasta "mods".
    /// É um MonoBehaviour normal: Update, LateUpdate, OnGUI etc. funcionam (só rodam com o mod ligado).
    /// </summary>
    public abstract class PawMod : MonoBehaviour
    {
        // ---- Informações (sobrescreva) ----
        public virtual string Nome { get { return GetType().Name; } }
        public virtual string Autor { get { return "?"; } }
        public virtual string Versao { get { return "1.0.0"; } }
        public virtual string Descricao { get { return ""; } }

        // ---- Coisas que o loader entrega pronto ----
        /// <summary>Log em BepInEx\LogOutput.log</summary>
        public ManualLogSource Log { get; internal set; }
        /// <summary>Config salva em mods\config\NomeDoMod.cfg</summary>
        public ConfigFile Config { get; internal set; }
        /// <summary>Harmony só deste mod (é desfeito sozinho quando o mod é desligado).</summary>
        public Harmony Harmony { get; internal set; }
        /// <summary>Pasta própria do mod (mods\NomeDoMod) pra imagens, sons etc.</summary>
        public string Pasta { get; internal set; }
        /// <summary>Arquivo .dll de onde o mod veio.</summary>
        public string Arquivo { get; internal set; }
        /// <summary>true depois que o gato principal apareceu na tela.</summary>
        public bool JogoPronto { get { return Jogo.Pronto; } }

        // ---- Ciclo de vida (sobrescreva o que precisar) ----
        /// <summary>Chamado 1 vez quando o .dll é carregado (mesmo com o mod desligado).</summary>
        public virtual void AoCarregar() { }
        /// <summary>Chamado quando o mod liga (no início, se estiver ligado, e quando você liga no menu).
        /// Lugar certo pra aplicar patches: Harmony.PatchAll(GetType().Assembly) ou PatchAll().</summary>
        public virtual void AoLigar() { }
        /// <summary>Chamado quando o mod desliga no menu. Os patches do Harmony deste mod já são desfeitos sozinhos.</summary>
        public virtual void AoDesligar() { }
        /// <summary>Chamado 1 vez quando o gato principal já existe (Cat.Instance pronto).</summary>
        public virtual void AoJogoFicarPronto() { }
        /// <summary>Monte aqui as opções do mod (aparecem no menu, no botão "Opções" do card do mod).
        /// Ex.: o.Chave(minhaConfig); o.Barra("Velocidade", 0, 5, () => vel, v => vel = v); o.Botao("Resetar", Resetar);
        /// Chamado uma vez, na primeira vez que alguém abre as opções.</summary>
        public virtual void CriarOpcoes(Opcoes o) { }

        /// <summary>Aplica todos os [HarmonyPatch] do .dll deste mod.</summary>
        protected void PatchAll()
        {
            Harmony.PatchAll(GetType().Assembly);
        }

        /// <summary>Pede pro jogo continuar desenhando a tela (ele pausa o desenho quando está parado).
        /// Chame com true pra animar e false quando parar. É contado: cada true precisa de um false.</summary>
        protected void PedirDesenho(bool ligar)
        {
            Jogo.PedirDesenho(ligar);
        }

        /// <summary>Carrega um PNG/JPG da pasta do mod (mods\NomeDoMod\arquivo.png). Null se não achar.</summary>
        protected Sprite CarregarImagem(string arquivo)
        {
            return Imagens.Carregar(Path.IsPathRooted(arquivo) ? arquivo : Path.Combine(Pasta, arquivo));
        }

        internal bool _ligado;
        internal bool _avisouPronto;
    }
}
