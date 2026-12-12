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
        /// <summary>Mods que não funcionam junto com este (nome, nome da classe, nome do .dll ou GUID).
        /// Se os dois estiverem ligados, o menu mostra os dois em vermelho.</summary>
        public virtual string[] Incompativeis { get { return null; } }
        /// <summary>Mods que este precisa pra funcionar (nome, classe, .dll ou GUID). Se faltar, fica vermelho.
        /// Dá pra pôr o link de download depois de uma barra: "OutroMod|https://site.com/OutroMod.dll".
        /// Aí o PawLoader pergunta ao jogador se quer baixar (só https e só .dll).</summary>
        public virtual string[] Requer { get { return null; } }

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

        // ---- Sala com os amigos (aba Amigos do menu) ----
        // Quem está no mesmo lobby do Bongo Cat e tem o PawLoader recebe o que você Compartilhar().
        // O mod deles desenha o efeito no SEU gato, na tela deles. Nada passa pela rede do jogo.
        // Compartilhe só efeitos do seu mod (nunca itens do jogo que a pessoa não tem).

        /// <summary>Manda um valor pros amigos da sala (null apaga). Ex.: Compartilhar("cor", "0.5").</summary>
        protected void Compartilhar(string chave, string valor)
        {
            Sala.Definir(Prefixo + chave, valor);
        }

        /// <summary>Manda uma imagem (PNG/JPG de até 512 KB) pros amigos da sala. false se não deu (o motivo vai pro log).</summary>
        protected bool CompartilharImagem(string chave, string arquivo)
        {
            if (arquivo == null) { Sala.Definir(Prefixo + chave, null); return true; }
            string erro;
            string v = Sala.RegistrarImagem(Path.IsPathRooted(arquivo) ? arquivo : Path.Combine(Pasta, arquivo), out erro);
            if (v == null) { Log.LogWarning(erro); Sala.Definir(Prefixo + chave, null); return false; }
            Sala.Definir(Prefixo + chave, v);
            return true;
        }

        /// <summary>Valor que o amigo compartilhou com o mesmo mod (null se não tem).</summary>
        protected string DoAmigo(Amigo amigo, string chave)
        {
            return Sala.Valor(amigo, Prefixo + chave);
        }

        /// <summary>Imagem que o amigo compartilhou. Pode vir null no começo: quando ela chegar, AoMudarAmigo é chamado de novo.</summary>
        protected Sprite ImagemDoAmigo(Amigo amigo, string chave)
        {
            return Sala.ImagemDoValor(Sala.Valor(amigo, Prefixo + chave));
        }

        /// <summary>Amigos com PawLoader no seu lobby agora.</summary>
        protected System.Collections.Generic.IList<Amigo> Amigos { get { return Sala.Amigos; } }

        /// <summary>Um amigo entrou, mudou algo, ou o gato dele apareceu/sumiu (amigo.Gato pode ser null).</summary>
        public virtual void AoMudarAmigo(Amigo amigo) { }
        /// <summary>Um amigo saiu da sala: tire os efeitos dele.</summary>
        public virtual void AoSairAmigo(Amigo amigo) { }

        internal string Prefixo { get { return GetType().FullName + "/"; } }

        internal bool _ligado;
        internal bool _avisouPronto;
    }
}
