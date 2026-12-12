<p align="center"><img src="docs/icone.png" width="128" alt="PawLoader"></p>

# PawLoader

**English** | [Português](README.pt-BR.md)

A mod loader for **Bongo Cat** (Steam). It installs with a single .exe, and every
mod is one `.dll` file you drop into the game's `mods` folder. In game,
**Ctrl+Shift+M** opens the PawLoader menu, which looks like Bongo Cat's own menu
and follows whatever UI theme you have equipped.

> Open platform, like BepInEx: a mod can change anything in the game (Harmony,
> `AccessTools`, `Traverse`, regular BepInEx plugins). Just be careful with online
> things: leaderboards, achievements and items live on Steam's servers, and messing
> with them can get your account banned.

## Install

<p align="center"><img src="docs/instalador.png" width="420" alt="installer"></p>

1. Download `PawLoader.exe` from the **Releases** tab.
2. Run it and click **Install / Update**. It finds Bongo Cat through Steam by itself.
   If Windows says it "protected your PC": *More info > Run anyway*.
3. Start Bongo Cat from Steam and press **Ctrl+Shift+M**.

To remove it, run the installer again and click **Uninstall**. Your `mods` folder is kept.

The installer and the in-game menu are in English by default; switch to Portuguese with the button in the installer or in the menu settings (gear tab).

### What goes into the game folder

```
BongoCat/
  winhttp.dll, doorstop_config.ini     Doorstop (starts BepInEx with the game)
  BepInEx/core/                        BepInEx 5, Harmony, MonoMod, Cecil
  BepInEx/libs_completas/              full mscorlib + PawLoader.System(.Core)
  BepInEx/plugins/PawLoader/           PawLoader itself
  mods/                                your mods (.dll) and mods/config/ (settings)
  CriarMod/                            kit to make a mod without installing anything
  assets/                              custom textures (PNG named like a game sprite)
```

No game file is changed.

## Using mods

- Drop the `.dll` into `mods` (with the game closed, or open it and click **Look for new mods**).
- Every mod has a checkbox in the menu that turns it on and off right away.
- **Options** shows up when the mod has settings.
- The gear tab changes the hotkey (you can record any combination), the menu size and the startup notice.
- Settings live in `mods/config/<ModName>.cfg` (plain text).
- Log: `BepInEx/LogOutput.log`. If BepInEx does not even start, the error is in `preloader_*.log` in the game folder.

## Friends room

Friends in the same Bongo Cat multiplayer lobby who also have PawLoader see each
other's mod effects (for example the Custom Accessory and the Rainbow Cat).

1. Every friend installs PawLoader with the same `.exe`.
2. Join the same lobby in Bongo Cat, like always.
3. That's it: the room connects by itself, no code to type. The **Friends** tab in the menu shows who has PawLoader.

Everyone needs the same mods turned on, because each friend's own mod draws the
effect. Your custom textures (the `assets` folder) for your own cat also show up
for friends; textures that look like another game skin stay only on your screen,
so nobody shows up with a paid skin they don't own. Anti-lag: images are shrunk to
512 px / 512 KB before sending, at most 8 images per person, everything received is
checked before it is opened, a friend who floods updates is ignored for a while, and
the **Hide** button next to a name turns off that person's effects for you. How it works: PawLoader uses its own channel (public MQTT servers, listed
in `BepInEx/config/br.pedroaires.pawloader.cfg`, section `Sala`). The room and
its encryption key come from the lobby you are in, so only people in that lobby
can read it, and everything is AES-encrypted before it leaves your PC. Nothing
goes through the game's servers. Game items and skins are never shared, only what
mods send. Turn it off in the Friends tab.

## Custom textures (no mod needed)

Drop a PNG into the game's `assets` folder with the **same name as a game sprite**
and it replaces that sprite, only on your screen. The default cat is
`CatLeft.png`, `CatLeftPunch.png`, `CatRight.png` and `CatRightPunch.png`
(every skin follows `<Name>Left`, `<Name>LeftPunch`, `<Name>Right`, `<Name>RightPunch`).

- Menu > gear tab > **Export game textures** writes `assets/_sprite_names.txt`
  (every sprite name and size) and a PNG copy of each one in `assets/_game_textures/`
  to use as a template.
- Subfolders work (`assets/MyPack/CatLeft.png`). PawLoader checks the folder every
  2 seconds, so you can edit with the game open. Delete the PNG to undo.
- A PNG with a different resolution keeps the same size on screen.
- Bigger images are shrunk to 1024 px; files over 8 MB are refused (with a notice).

## Making a mod

You don't need to install anything: Windows already ships the C# compiler (.NET Framework 4, C# 5).

1. Open the `CriarMod` folder inside the game folder and edit `MeuMod.cs`.
2. Close Bongo Cat and double-click `COMPILAR.bat`. You get `mods/MeuMod.dll`.
3. Start the game. Your mod shows up in the menu.

Prefer Visual Studio or Rider? Create a *Class Library (.NET Framework 4.x)* and
reference the same dlls `COMPILAR.bat` uses (see [Libraries](#libraries)).

The API names are in Portuguese (the project started that way). Each table below gives the meaning.

### Smallest possible mod

```csharp
using PawLoader;
using HarmonyLib;
using UnityEngine;

public class MyMod : PawMod
{
    public override string Nome { get { return "My Mod"; } }        // name
    public override string Autor { get { return "You"; } }          // author
    public override string Versao { get { return "1.0.0"; } }       // version
    public override string Descricao { get { return "Counts keys."; } } // description

    public static int Keys;

    public override void AoLigar() { PatchAll(); }   // "on enable"

    public override void CriarOpcoes(Opcoes o)       // "create options"
    {
        o.Botao("Reset", () => Keys = 0);            // button
    }

    void OnGUI() { GUI.Label(new Rect(20, 20, 300, 30), "Keys: " + Keys); }
}

[HarmonyPatch(typeof(BongoCat.Cat), "Tap")]
static class CountKey
{
    static void Postfix() { MyMod.Keys++; }
}
```

### `PawMod` class

Every mod inherits from `PawLoader.PawMod`, a regular Unity `MonoBehaviour`
(`Update`, `LateUpdate`, `OnGUI` etc. work and only run while the mod is on).

| Override | When it runs |
|---|---|
| `Nome`, `Autor`, `Versao`, `Descricao` | name, author, version, description shown in the menu |
| `AoCarregar()` | "on load": once, when the `.dll` loads (even if disabled) |
| `AoLigar()` | "on enable": at startup and when turned on in the menu. Call `PatchAll()` here |
| `AoDesligar()` | "on disable": when turned off in the menu. Harmony patches are removed for you |
| `AoJogoFicarPronto()` | "on game ready": once, when the main cat exists |
| `CriarOpcoes(Opcoes o)` | "create options": builds the mod's options in the menu (once, the first time they open) |

| Ready to use | What it is |
|---|---|
| `Log` | BepInEx logger (`Log.LogInfo("hi")`) |
| `Config` | BepInEx config saved in `mods/config/<Name>.cfg` |
| `Harmony` | a Harmony instance just for this mod |
| `Pasta` | "folder": `mods/<Name>/`, for images, sounds etc. |
| `Arquivo` | "file": path of the `.dll` |
| `JogoPronto` | "game ready": `true` after the cat shows up |
| `PatchAll()` | applies every `[HarmonyPatch]` in your `.dll` |
| `PedirDesenho(bool)` | "request drawing", see `Jogo.PedirDesenho` below |

### Menu options (`Opcoes`)

Everything gets the Bongo Cat look automatically. Values are read again every
frame, so the menu always shows the current value.

```csharp
public override void CriarOpcoes(Opcoes o)
{
    o.Titulo("Colors");                                        // title
    o.Texto("A small explanation.");                           // text
    o.Chave(myBoolConfig);                                     // checkbox ("switch")
    o.Chave("Glow", () => glow, v => glow = v);
    o.Barra(myFloatConfig, 0f, 5f);                            // slider with the paw ("bar")
    o.Barra("Speed", 0f, 5f, () => speed, v => speed = v, 2); // 2 decimals
    o.Inteiro("Amount", 1, 10, () => amount, v => amount = v); // integer slider
    o.Escolha("Mode", new[] { "Pink", "Blue" }, () => mode, v => mode = v); // choice
    o.Botao("Reset", () => Reset());                           // button
    o.Espaco(8);                                               // spacing
}
```

`o.Pai` ("parent") is the `Transform` that holds the options, if you want to build your own uGUI.

### `Jogo` ("Game") class

| Function | What it does |
|---|---|
| `Jogo.Gato` | the main cat (`BongoCat.Cat.Instance`), or `null` |
| `Jogo.Pronto` | `true` if the cat exists |
| `Jogo.Campo<T>(obj, "_name")` | reads a field, even private |
| `Jogo.MudarCampo(obj, "_name", value)` | changes a field, even private |
| `Jogo.PedirDesenho(true/false)` | Bongo Cat stops drawing the screen while idle to save CPU/GPU. Ask `true` to animate something on your own and `false` when you stop. It is counted: every `true` needs a `false` |

### Custom accessories (your own images)

A mod can bring its own PNG/JPG and draw it on the cat, only on your screen.

```csharp
Sprite crown = CarregarImagem("crown.png");          // "load image" from mods/<ModName>/
Acessorio a = Acessorio.Criar(crown, "Crown");        // "accessory": follows the cat
a.Deslocamento = new Vector2(0, 10);                  // offset
a.Escala = 1.2f;                                      // scale
a.Rotacao = 15f;                                      // rotation
a.NaFrente = true;                                    // in front (false = behind the cat)
a.Visivel = true;                                     // visible
a.Remover();                                          // remove
```

The image goes in the same place and size as the game's hats, so draw it like
them: a square image with the cat in the middle. `Imagens.Carregar(path)` loads
any file, and `Imagens.ListarPngs(folder)` lists PNGs.
`a.PodeArrastar = true` lets you drag it with the mouse (wheel = size, Shift+wheel = rotate),
and `Jogo.Skin(Jogo.Gato)` tells which skin the cat is wearing, so you can save a position per skin.
Ready example: **Custom Accessory** ([`src/Exemplos/MeuAcessorio.cs`](src/Exemplos/MeuAcessorio.cs)),
already installed: drop PNGs into `mods/Custom Accessory/` and pick them in the menu,
with sliders for position, size and rotation, or "Move with the mouse". The position
is saved per skin (`mods/Custom Accessory/posicoes.txt`), because every cat model has its head in a different place.

The friends room never sends textures that look like a paid game skin.

### Compatibility, dependencies and updates
Every mod in the menu gets a badge: **green** (compatible), **yellow** (possible
conflict: two mods patch the same game method, a needed mod is off, the .dll only
half loaded) or **red** (incompatible: same mod twice, missing required mod, declared
incompatible with another mod that is on, or two mods replacing the same method).
Declare it in your mod:

```csharp
public override string[] Incompativeis { get { return new[] { "OtherMod" }; } }
public override string[] Requer { get { return new[] { "LibMod|https://example.com/LibMod.dll" }; } }
```

With a link after `|`, PawLoader shows the full link and asks the player whether to
install it (https only, .NET .dll only, up to 20 MB). PawLoader also checks this
repo's GitHub releases once per start and tells you when a new version is out
(`AvisarVersaoNova` in the config turns it off).

### Sharing with the friends room

```csharp
Compartilhar("color", "0.5");                 // "share" a value with the room (null removes it)
CompartilharImagem("img", "crown.png");       // share a PNG from the mod folder (up to 512 KB)

public override void AoMudarAmigo(Amigo friend)   // a friend joined or changed something
{
    string color = DoAmigo(friend, "color");      // what they shared with this same mod
    Sprite img = ImagemDoAmigo(friend, "img");    // may be null at first; this runs again when it arrives
    // friend.Gato = their cat on your screen (null when hidden), friend.Nome = their name
}
public override void AoSairAmigo(Amigo friend) { /* remove their effect */ }
```

Values are per mod, so two mods never clash. `Acessorio.Criar(sprite, "name", friend.Gato)`
puts an accessory on a friend's cat. Both examples use this.

### Harmony

[Harmony](https://harmony.pardeike.net/) runs your code before or after **any**
method in any of the game's `.dll`s:

```csharp
[HarmonyPatch(typeof(BongoCat.Cat), "Tap")]
static class MyPatch
{
    static void Postfix() { /* after the method */ }
    // static bool Prefix() { return true; }  // before; return false skips the original
}
```

Use `typeof(Class)`. With the name as a string (`"BongoCat.Cat"`) Harmony cannot find the type.
Full example: [`src/Exemplos/ArcoIris.cs`](src/Exemplos/ArcoIris.cs) (the "Rainbow Cat").

### Libraries

A mod compiles against:

| Dll | Where | What for |
|---|---|---|
| `mscorlib.dll` | `BepInEx/libs_completas` | full .NET (the game's is stripped) |
| every other dll in `BongoCat_Data/Managed` | game folder | `Assembly-CSharp` (the game's code: `BongoCat.*`), `UnityEngine.*`, `UnityEngine.UI`, `Unity.TextMeshPro`, `DOTween`, `Newtonsoft.Json`... |
| `BepInEx.dll`, `0Harmony.dll` | `BepInEx/core` | config, logging, Harmony |
| `PawLoader.dll` | `BepInEx/plugins/PawLoader` | `PawMod`, `Opcoes`, `Jogo`, `Acessorio`, `Imagens` |

**Important:** this game ships a *stripped* Unity (the build only keeps what the
game uses). If the compiler says something "does not contain a definition"
(e.g. `Color.HSVToRGB`, `Mathf.MoveTowards`, `GUILayout`), that function does not
exist in the game. Write your own. In `OnGUI` only `GUI.Label` and `GUI.Box`
exist; for real UI use uGUI (Canvas + Image + TextMeshProUGUI), which the game uses.

### Notes about the Bongo Cat window

- The window is transparent and as big as the monitor; outside the game's UI,
  clicks pass through to the desktop. A `Canvas` with a `GraphicRaycaster` is already treated as clickable.
- The game pauses drawing while idle. To animate, use `PedirDesenho(true)`.

## How it works inside

Bongo Cat uses Unity 6000.2.8 (Mono) with *managed stripping*: `mscorlib`,
`System` and the Unity modules ship without everything the game does not use,
and BepInEx/Harmony cannot run like that. PawLoader:

1. Builds `mscorlib` from Unity's Mono fork (`Unity-Technologies/mono`, branch
   `unity-6000.2-mbe`, profile `unityjit-win32`) with the same corlib version as
   the game, and puts it in `BepInEx/libs_completas` (Doorstop loads from there
   first through `dll_search_path_override`).
2. Patches that `mscorlib` so the game's stripped types keep loading
   (`ferramentas/Fix.cs`, `Fix2.cs`).
3. Builds full `System` and `System.Core`, renamed to `PawLoader.System` and
   `PawLoader.System.Core`, and rewrites the references in BepInEx, Harmony,
   MonoMod and Cecil to them (`ferramentas/Rw.cs`, `Fix3.cs`). The game keeps its
   own libraries and BepInEx gets the full ones.
4. The menu is uGUI + TextMeshPro and copies, at runtime, the images, colors and
   fonts of the game's own menu (`src/Loader/Tema.cs`).

## Building PawLoader

On Linux with Mono (`apt install mono-mcs mono-devel`):

```sh
G=<game folder>/BongoCat_Data/Managed
L=<folder with mscorlib.dll, PawLoader.System*.dll, BepInEx.dll, 0Harmony.dll>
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

The installer (`src/Instalador`) is WinForms; its payload is embedded as a
`pacote.bin` made by `ferramentas/empacotar.py`.

## License

MIT, Pedro Aires. See [LICENSE](LICENSE) and [TERCEIROS.md](TERCEIROS.md)
(third-party: BepInEx is LGPL-2.1; Harmony, MonoMod, Cecil and the Mono class libraries are MIT).
Fan project, unofficial and not affiliated with the makers of Bongo Cat.
