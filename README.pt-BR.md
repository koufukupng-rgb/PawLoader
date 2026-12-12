<p align="center"><img src="docs/icone.png" width="128" alt="PawLoader"></p>

# PawLoader

[English](README.md) | **Português**

Carregador de mods pro **Bongo Cat** (Steam). Instala com um .exe só, e cada mod
é um arquivo `.dll` que você joga na pasta `mods` do jogo. No jogo, **Ctrl+Shift+M**
abre o menu do PawLoader, que tem a cara do menu do próprio Bongo Cat e segue o
tema de interface que você estiver usando.

> Plataforma livre, igual ao BepInEx: um mod pode mexer em qualquer coisa do jogo
> (Harmony, `AccessTools`, `Traverse`, plugins BepInEx normais). Só cuidado com o
> que é online: ranking, conquistas e itens ficam nos servidores da Steam, e mexer
> neles pode dar ban na conta. A **sala com os amigos** (abaixo) só mostra efeitos
> de mod pra quem também tem PawLoader, e nunca manda textura que pareça skin paga.

## Instalar

<p align="center"><img src="docs/instalador.png" width="420" alt="installer"></p>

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
  assets/                              texturas personalizadas (PNG com nome de sprite do jogo)
```

Nenhum arquivo do jogo é alterado.

## Usar mods

- Jogue o `.dll` em `mods` (com o jogo fechado, ou aberto e clique em **Procurar mods novos**).
- Cada mod tem uma caixinha no menu: liga e desliga na hora.
- **Opções** aparece quando o mod tem configurações.
- A aba da engrenagem muda o atalho (dá pra gravar qualquer combinação), o tamanho do menu e o aviso de quando o jogo abre.
- Configs ficam em `mods/config/<NomeDoMod>.cfg` (dá pra editar no Bloco de Notas).
- Log: `BepInEx/LogOutput.log`. Se o BepInEx nem iniciar, o erro fica em `preloader_*.log` na pasta do jogo.

## Sala com os amigos

Amigos no mesmo lobby do multiplayer do Bongo Cat que também têm PawLoader veem
os efeitos de mod uns dos outros (por exemplo o Custom Accessory e o Rainbow Cat).

1. Cada amigo instala o PawLoader com o mesmo `.exe`.
2. Entrem no mesmo lobby do Bongo Cat, como sempre.
3. Pronto: a sala conecta sozinha, sem código. A aba **Amigos** do menu mostra quem tem PawLoader.

Todo mundo precisa ter os mesmos mods ligados, porque é o mod de cada um que
desenha o efeito. As suas texturas personalizadas (pasta `assets`) do seu gato também
aparecem pros amigos; textura que parece outra skin do jogo fica só na sua tela, pra
ninguém aparecer com skin paga que não tem. Anti-lag: imagens reduzidas pra 512 px /
512 KB antes de mandar, no máximo 8 por pessoa, tudo que chega é conferido antes de
abrir, quem manda atualização demais fica ignorado um tempo, e o botão **Esconder** do
lado do nome desliga os efeitos daquela pessoa pra você. Por dentro: o PawLoader usa um canal próprio (servidores MQTT
públicos, listados em `BepInEx/config/br.pedroaires.pawloader.cfg`, seção `Sala`).
A sala e a chave vêm do lobby onde você está, então só quem está nele consegue ler,
e tudo sai do PC criptografado (AES). Nada passa pelos servidores do jogo. Itens e
skins do jogo nunca são compartilhados, só o que os mods mandam. Desliga na aba Amigos.

## Texturas personalizadas (sem mod)

Coloque um PNG na pasta `assets` do jogo com o **mesmo nome de um sprite do jogo**
e ele troca esse sprite, só na sua tela. O gato padrão é `CatLeft.png`,
`CatLeftPunch.png`, `CatRight.png` e `CatRightPunch.png` (toda skin segue
`<Nome>Left`, `<Nome>LeftPunch`, `<Nome>Right`, `<Nome>RightPunch`).

- Menu > engrenagem > **Exportar texturas do jogo** grava `assets/_sprite_names.txt`
  (todos os nomes e tamanhos) e uma cópia PNG de cada um em `assets/_game_textures/`
  pra usar de molde.
- Subpastas funcionam (`assets/MeuPack/CatLeft.png`). O PawLoader confere a pasta a
  cada 2 segundos, então dá pra editar com o jogo aberto. Apague o PNG pra desfazer.
- PNG com outra resolução fica do mesmo tamanho na tela.
- Imagens maiores são reduzidas pra 1024 px; arquivo acima de 8 MB é recusado (com aviso).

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
`a.PodeArrastar = true` deixa arrastar com o mouse (rodinha = tamanho, Shift+rodinha = girar),
e `Jogo.Skin(Jogo.Gato)` diz qual skin o gato está usando, pra salvar a posição por skin.
A posição do Custom Accessory fica salva por skin (`mods/Custom Accessory/posicoes.txt`),
porque cada modelo de gato tem a cabeça num lugar.
Exemplo pronto: **Custom Accessory** ([`src/Exemplos/MeuAcessorio.cs`](src/Exemplos/MeuAcessorio.cs)),
que já vem instalado: jogue PNGs em `mods/Custom Accessory/` e escolha no menu,
com barras de posição, tamanho e rotação.

A sala não manda pros amigos texturas que pareçam skin paga do jogo.

### Compatibilidade, dependências e atualização
Cada mod no menu tem um selo: **verde** (compatível), **amarelo** (possível conflito:
dois mods mexem no mesmo método do jogo, falta ligar um mod necessário, o .dll só
carregou pela metade) ou **vermelho** (incompatível: mesmo mod duas vezes, falta mod
obrigatório, declarado incompatível com outro que está ligado, ou dois mods
substituindo o mesmo método). No seu mod:

```csharp
public override string[] Incompativeis { get { return new[] { "OutroMod" }; } }
public override string[] Requer { get { return new[] { "LibMod|https://site.com/LibMod.dll" }; } }
```

Com um link depois do `|`, o PawLoader mostra o link inteiro e pergunta se o jogador
quer instalar (só https, só .dll .NET, até 20 MB). Ele também olha as releases deste
repositório uma vez por início e avisa quando sai versão nova (`AvisarVersaoNova` no
config desliga).

### Compartilhar com a sala

```csharp
Compartilhar("cor", "0.5");                   // manda um valor pra sala (null apaga)
CompartilharImagem("img", "coroa.png");       // manda um PNG da pasta do mod (até 512 KB)

public override void AoMudarAmigo(Amigo amigo)    // um amigo entrou ou mudou algo
{
    string cor = DoAmigo(amigo, "cor");           // o que ele compartilhou com este mesmo mod
    Sprite img = ImagemDoAmigo(amigo, "img");     // pode vir null; isto roda de novo quando chegar
    // amigo.Gato = o gato dele na sua tela (null se escondido), amigo.Nome = o nome
}
public override void AoSairAmigo(Amigo amigo) { /* tira o efeito dele */ }
```

Os valores são separados por mod, então dois mods nunca se misturam.
`Acessorio.Criar(sprite, "nome", amigo.Gato)` põe um acessório no gato de um amigo.
Os dois exemplos usam isso.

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
  -r:$G/UnityEngine.ImageConversionModule.dll -r:$G/Assembly-CSharp.dll \
  -r:$G/Heathen.Steamworks.dll -r:$G/com.rlabrecque.steamworks.net.dll \
  -resource:icone.raw,PawLoader.icone.raw -out:PawLoader.dll src/Loader/*.cs
```

O instalador (`src/Instalador`) é WinForms; o conteúdo vai embutido num
`pacote.bin` feito por `ferramentas/empacotar.py`.

## Licença

MIT, Pedro Aires. Veja [LICENSE](LICENSE) e [TERCEIROS.md](TERCEIROS.md)
(BepInEx é LGPL-2.1; Harmony, MonoMod, Cecil e as bibliotecas do Mono são MIT).
Projeto de fã, não oficial e sem ligação com os criadores do Bongo Cat.
