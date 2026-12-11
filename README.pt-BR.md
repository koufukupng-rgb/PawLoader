<p align="center"><img src="docs/icone.png" width="128" alt="PawLoader"></p>

# PawLoader

[English](README.md) | **Português**

Carregador de mods pro **Bongo Cat** (Steam). Instala com um .exe só, e cada mod
é um arquivo `.dll` que você joga na pasta `mods` do jogo. No jogo, **Ctrl+Shift+M**
abre o menu do PawLoader, que tem a cara do menu do próprio Bongo Cat e segue o
tema de interface que você estiver usando.

> Combinado do projeto: mods são só pra coisas na **sua** tela (visual, sons,
> informação). Nada de mexer em pontos, baús/itens da Steam, ranking, lobby ou
> no que o jogo manda pros outros jogadores. Isso é trapaça e pode dar ban na Steam.
> Por isso o PawLoader não tem nada de rede: quem quiser ver o efeito de um mod
> instala o mesmo `.dll`.

## Instalar

1. Baixe o `PawLoader.exe` na aba **Releases**.
2. Rode e clique em **Instalar / Atualizar** (ele acha o Bongo Cat sozinho pela Steam).
   Se o Windows avisar "protegeu o computador": *Mais informações > Executar assim mesmo*.
3. Abra o Bongo Cat pela Steam e aperte **Ctrl+Shift+M**.

O instalador e o menu vêm em inglês; o botão "Português" no instalador e a aba da engrenagem no menu trocam o idioma.

Pra tirar: rode o instalador de novo e clique em **Desinstalar**. A pasta `mods` fica guardada.

### O que vai pra pasta do jogo

```
BongoCat/
  winhttp.dll, doorstop_config.ini     Doorstop (faz o BepInEx iniciar junto com o jogo)
  BepInEx/core/                        BepInEx 5, Harmony, MonoMod, Cecil
  BepInEx/libs_completas/              mscorlib completo + PawLoader.System(.Core)
  BepInEx/plugins/PawLoader/           o PawLoader
  mods/                                seus mods (.dll) e mods/config/ (configs)
  CriarMod/                            kit pra fazer mod sem instalar nada
```

Nenhum arquivo do jogo é alterado.

## Usar mods

- Jogue o `.dll` em `mods` (com o jogo fechado, ou aberto e clique em **Procurar mods novos**).
- Cada mod tem uma caixinha no menu: liga e desliga na hora.
- **Opções** aparece quando o mod tem configurações.
- A aba da engrenagem muda o atalho (dá pra gravar qualquer combinação), o tamanho do menu e o aviso de quando o jogo abre.
- Configs ficam em `mods/config/<NomeDoMod>.cfg` (dá pra editar no Bloco de Notas).
- Log: `BepInEx/LogOutput.log`. Se o BepInEx nem iniciar, o erro fica em `preloader_*.log` na pasta do jogo.

## Fazer um mod

Não precisa instalar nada: o Windows já vem com o compilador de C# (.NET Framework 4, C# 5).

1. Abra a pasta `CriarMod` dentro da pasta do jogo e edite o `MeuMod.cs`.
2. Feche o Bongo Cat e dê dois cliques no `COMPILAR.bat`. Sai `mods/MeuMod.dll`.
3. Abra o jogo. Seu mod aparece no menu.

Quer usar Visual Studio/Rider? Crie uma *Class Library (.NET Framework 4.x)* e
referencie as mesmas dlls que o `COMPILAR.bat` usa (lista em [Bibliotecas](#bibliotecas)).

### O menor mod possível

```csharp
using PawLoader;
using HarmonyLib;
using UnityEngine;

public class MeuMod : PawMod
{
    public override string Nome { get { return "Meu Mod"; } }
    public override string Autor { get { return "Pedro"; } }
    public override string Versao { get { return "1.0.0"; } }
    public override string Descricao { get { return "Conta as teclas."; } }

    public static int Teclas;

    public override void AoLigar() { PatchAll(); }

    public override void CriarOpcoes(Opcoes o)
    {
        o.Botao("Zerar", () => Teclas = 0);
    }

    void OnGUI() { GUI.Label(new Rect(20, 20, 300, 30), "Teclas: " + Teclas); }
}

[HarmonyPatch(typeof(BongoCat.Cat), "Tap")]
static class ContarTecla
{
    static void Postfix() { MeuMod.Teclas++; }
}
```

### Classe `PawMod`

Todo mod herda de `PawLoader.PawMod`, que é um `MonoBehaviour` normal da Unity
(`Update`, `LateUpdate`, `OnGUI` etc. funcionam e só rodam com o mod ligado).

| Sobrescreva | Quando roda |
|---|---|
| `Nome`, `Autor`, `Versao`, `Descricao` | textos que aparecem no menu |
| `AoCarregar()` | 1 vez, quando o `.dll` carrega (mesmo desligado) |
| `AoLigar()` | quando o mod liga (no início e pelo menu). Lugar de chamar `PatchAll()` |
| `AoDesligar()` | quando desliga pelo menu. Os patches do Harmony saem sozinhos |
| `AoJogoFicarPronto()` | 1 vez, quando o gato principal já existe |
| `CriarOpcoes(Opcoes o)` | monta as opções do mod no menu (1 vez, na primeira vez que abre) |

| Já vem pronto | O que é |
|---|---|
| `Log` | log do BepInEx (`Log.LogInfo("oi")`) |
| `Config` | config do BepInEx salva em `mods/config/<Nome>.cfg` |
| `Harmony` | Harmony só deste mod |
| `Pasta` | `mods/<Nome>/`, pra imagens, sons etc. |
| `Arquivo` | caminho do `.dll` |
| `JogoPronto` | `true` depois que o gato apareceu |
| `PatchAll()` | aplica todos os `[HarmonyPatch]` do seu `.dll` |
| `PedirDesenho(bool)` | veja `Jogo.PedirDesenho` abaixo |

### Opções no menu (`Opcoes`)

Tudo ganha o visual do Bongo Cat sozinho. Os valores são lidos de novo a cada
quadro, então o menu sempre mostra o valor atual.

```csharp
public override void CriarOpcoes(Opcoes o)
{
    o.Titulo("Cores");
    o.Texto("Um texto pequeno explicando.");
    o.Chave(minhaConfigBool);                                  // caixinha de marcar
    o.Chave("Brilho", () => brilho, v => brilho = v);
    o.Barra(minhaConfigFloat, 0f, 5f);                         // barra com a patinha
    o.Barra("Velocidade", 0f, 5f, () => vel, v => vel = v, 2); // 2 casas decimais
    o.Inteiro("Quantidade", 1, 10, () => qtd, v => qtd = v);
    o.Escolha("Modo", new[] { "Rosa", "Azul" }, () => modo, v => modo = v);
    o.Botao("Resetar", () => Resetar());
    o.Espaco(8);
}
```

`o.Pai` é o `Transform` onde as opções ficam, pra quem quiser montar coisa própria com uGUI.

### Classe `Jogo`

| Função | O que faz |
|---|---|
| `Jogo.Gato` | o gato principal (`BongoCat.Cat.Instance`), ou `null` |
| `Jogo.Pronto` | `true` se o gato já existe |
| `Jogo.Campo<T>(obj, "_nome")` | lê um campo, até privado |
| `Jogo.MudarCampo(obj, "_nome", valor)` | muda um campo, até privado |
| `Jogo.PedirDesenho(true/false)` | o Bongo Cat para de desenhar a tela quando está parado, pra gastar menos PC. Peça `true` pra animar algo sozinho e `false` quando parar. É contado: cada `true` precisa de um `false` |

### Acessórios personalizados (imagens suas)

Um mod pode trazer PNG/JPG próprio e desenhar no gato, só na sua tela.

```csharp
Sprite coroa = CarregarImagem("coroa.png");           // da pasta mods/<NomeDoMod>/
Acessorio a = Acessorio.Criar(coroa, "Coroa");        // acompanha o gato sozinho
a.Deslocamento = new Vector2(0, 10);
a.Escala = 1.2f;
a.Rotacao = 15f;
a.NaFrente = true;                                    // false = atrás do gato
a.Visivel = true;
a.Remover();
```

A imagem fica no mesmo lugar e tamanho dos chapéus do jogo, então desenhe igual
a eles: imagem quadrada com o gato no meio. `Imagens.Carregar(caminho)` carrega
qualquer arquivo e `Imagens.ListarPngs(pasta)` lista os PNGs.
Exemplo pronto: **Custom Accessory** ([`src/Exemplos/MeuAcessorio.cs`](src/Exemplos/MeuAcessorio.cs)),
que já vem instalado: jogue PNGs em `mods/Custom Accessory/` e escolha no menu,
com barras de posição, tamanho e rotação.

Não use isso pra mostrar item pago do jogo que você não tem: é o tipo de coisa
que a regra do projeto proíbe.

### Harmony

[Harmony](https://harmony.pardeike.net/) roda código seu antes ou depois de
**qualquer** função de qualquer `.dll` do jogo:

```csharp
[HarmonyPatch(typeof(BongoCat.Cat), "Tap")]
static class MeuPatch
{
    static void Postfix() { /* depois da função */ }
    // static bool Prefix() { return true; }  // antes; return false pula a original
}
```

Use `typeof(Classe)`. Com o nome em texto (`"BongoCat.Cat"`) o Harmony não acha o tipo.
Exemplo completo: [`src/Exemplos/ArcoIris.cs`](src/Exemplos/ArcoIris.cs).

### Bibliotecas

O mod compila contra:

| Dll | Onde fica | Pra quê |
|---|---|---|
| `mscorlib.dll` | `BepInEx/libs_completas` | .NET completo (o do jogo vem cortado) |
| todas as outras de `BongoCat_Data/Managed` | pasta do jogo | `Assembly-CSharp` (código do jogo: `BongoCat.*`), `UnityEngine.*`, `UnityEngine.UI`, `Unity.TextMeshPro`, `DOTween`, `Newtonsoft.Json`... |
| `BepInEx.dll`, `0Harmony.dll` | `BepInEx/core` | config, log, Harmony |
| `PawLoader.dll` | `BepInEx/plugins/PawLoader` | `PawMod`, `Opcoes`, `Jogo`, `Acessorio`, `Imagens` |

**Importante:** a Unity deste jogo vem *cortada* (o build só guarda o que o jogo
usa). Se o compilador disser que algo "não contém uma definição" (ex.:
`Color.HSVToRGB`, `Mathf.MoveTowards`, `GUILayout`), essa função não existe no
jogo. Escreva a sua versão. No `OnGUI` só existem `GUI.Label` e `GUI.Box`; pra
interface de verdade use uGUI (Canvas + Image + TextMeshProUGUI), que o jogo usa.

### Dicas da janela do Bongo Cat

- A janela é transparente e do tamanho do monitor; fora da interface o clique
  atravessa pra área de trabalho. Um `Canvas` com `GraphicRaycaster` já é tratado como clicável.
- O jogo pausa o desenho quando está parado. Pra animar, use `PedirDesenho(true)`.

## Como funciona por dentro

O Bongo Cat usa Unity 6000.2.8 (Mono) com *managed stripping*: `mscorlib`,
`System` e os módulos da Unity vêm sem tudo que o jogo não usa, e o BepInEx/Harmony
não rodam assim. O PawLoader:

1. Compila o `mscorlib` do fork de Mono da Unity (`Unity-Technologies/mono`,
   branch `unity-6000.2-mbe`, perfil `unityjit-win32`), com a mesma versão de
   corlib do jogo, e põe em `BepInEx/libs_completas` (o Doorstop carrega dali
   primeiro via `dll_search_path_override`).
2. Ajusta esse `mscorlib` pra não quebrar os tipos do jogo cortado
   (`ferramentas/Fix.cs`, `Fix2.cs`).
3. Compila `System` e `System.Core` completos, mas renomeados pra
   `PawLoader.System` e `PawLoader.System.Core`, e reescreve as referências do
   BepInEx/Harmony/MonoMod/Cecil pra eles (`ferramentas/Rw.cs`, `Fix3.cs`).
   Assim o jogo continua com as libs dele e o BepInEx usa as completas.
4. O menu é feito em uGUI + TextMeshPro e copia na hora as imagens, cores e
   fontes do menu do próprio jogo (`src/Loader/Tema.cs`).

## Compilar o PawLoader

No Linux, com Mono (`apt install mono-mcs mono-devel`):

```sh
G=<pasta do jogo>/BongoCat_Data/Managed
L=<pasta com mscorlib.dll, PawLoader.System*.dll, BepInEx.dll, 0Harmony.dll>
python3 -c "from PIL import Image;import struct;im=Image.open('src/Loader/res/icone.png').convert('RGBA');open('icone.raw','wb').write(struct.pack('<ii',*im.size)+im.tobytes())"
mcs -target:library -nostdlib -noconfig -r:$L/mscorlib.dll -r:$L/PawLoader.System.dll \
  -r:$L/PawLoader.System.Core.dll -r:$L/BepInEx.dll -r:$L/0Harmony.dll \
  -r:$G/UnityEngine.CoreModule.dll -r:$G/UnityEngine.UI.dll -r:$G/Unity.TextMeshPro.dll \
  -r:$G/UnityEngine.UIModule.dll -r:$G/UnityEngine.InputLegacyModule.dll \
  -r:$G/UnityEngine.TextRenderingModule.dll -r:$G/UnityEngine.IMGUIModule.dll -r:$G/UnityEngine.dll \
  -resource:icone.raw,PawLoader.icone.raw -out:PawLoader.dll src/Loader/*.cs
```

O instalador (`src/Instalador`) é WinForms; o conteúdo vai embutido num
`pacote.bin` feito por `ferramentas/empacotar.py`.

## Licença

MIT, Pedro Aires. Veja [LICENSE](LICENSE) e [TERCEIROS.md](TERCEIROS.md)
(BepInEx é LGPL-2.1; Harmony, MonoMod, Cecil e as bibliotecas do Mono são MIT).
Projeto de fã, não oficial e sem ligação com os criadores do Bongo Cat.
