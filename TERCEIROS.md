# Coisas de terceiros

O código do PawLoader (pasta `src`) é MIT, de Daniel Borges (veja `LICENSE`).
O instalador também leva coisas de outros projetos, cada uma com a licença dela:

| O quê | De onde | Licença |
|---|---|---|
| BepInEx 5.4.23.6 (BepInEx.dll, BepInEx.Preloader.dll, winhttp.dll do Doorstop) | https://github.com/BepInEx/BepInEx | LGPL-2.1 |
| HarmonyX / 0Harmony.dll | https://github.com/BepInEx/HarmonyX | MIT |
| MonoMod (MonoMod.Utils, MonoMod.RuntimeDetour) | https://github.com/MonoMod/MonoMod | MIT |
| Mono.Cecil | https://github.com/jbevain/cecil | MIT |
| mscorlib, PawLoader.System, PawLoader.System.Core (compilados do fork da Unity, branch `unity-6000.2-mbe`) | https://github.com/Unity-Technologies/mono | MIT (bibliotecas de classe do Mono) |

As dlls do BepInEx/Harmony/MonoMod/Cecil foram reescritas (só as referências
`System` -> `PawLoader.System`), sem mudar o código delas.

Bongo Cat é do estúdio dele. Este projeto não é oficial, não vem com nada do
jogo e não é ligado aos criadores do Bongo Cat. O menu usa as imagens e fontes
do próprio jogo já instalado no PC, lidas na hora.
