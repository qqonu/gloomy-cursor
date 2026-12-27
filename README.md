# bear cursor ʕ•ᴥ•ʔ ♡

![bear cursor](docs/demo.gif)

hii! i made a little pink baby bear that lives on your pointer ✧

it crawls after your cursor, pats what you click, carries what you drag, hangs from the page when you scroll, gets dizzy if you shake it, plays with its cubes while an app opens, and sits down to draw on the floor when you leave it alone ( ˘ω˘ )

free, no sounds, no internet. for mac and windows ♪

*[en español más abajo](#en-español)*

## ♡ who made what

- **the original idea is [cat cursor](https://cat-cursor-xi.vercel.app), by bitan paul ([@bitan_builds](https://x.com/bitan_builds)).** go and see it, it's so good! this one is a separate version with a bear, written from scratch: none of its code or drawings are in here.
- there is also a community cat for mac: [0xlau/CatCursor](https://github.com/0xlau/CatCursor).
- the bear is **gloomy bear, a character by mori chack** (@gloomybearofficial). this is **unofficial fan art**: not affiliated with, endorsed by or sponsored by its author or rights holders, and it makes no money. if you hold the rights and want something changed or removed, open an issue and it will be done.

## ✧ download

everything is in **[releases](../../releases/latest)**.

**mac** (macOS 14 or later)

1. download `Bear-Cursor-Mac-1.20.zip` and unzip it.
2. move **Bear Cursor** to Applications and open it.
3. it isn't notarised by apple, so the first time your mac will stop it: go to **System Settings > Privacy & Security**, scroll down and press **Open Anyway**.

it is made for apple silicon. the download also has an intel version, which hasn't been tried on a real intel mac.

**windows** (10 and 11)

1. download `Bear-Cursor-Windows-1.20.zip` and unzip it.
2. open **Bear Cursor.exe**. there is nothing to install.
3. it isn't signed, so windows may warn you: press **More info > Run anyway**.

the windows version is new. it is tested automatically on github's windows machines, not yet on lots of real computers, so if something looks odd please open an issue ♡

*only open it if you trust where you got it: all the code is here to read, or to build yourself.*

## ✧ its little window

open the app again to see it: size, pointer, clothes, language (english / spanish) and a preview of its 12 animations. on a mac it shows up in screen recordings and steps out of screenshots. on windows it steps out when you press Win + Shift + S.

## ✧ build it

mac:

```bash
xcode-select --install   # only if you don't have the tools
./build.sh
```

windows: double-click `windows\build.bat`. the compiler already comes with windows.

swift and appkit on the mac, c# on windows, no dependencies. `Rig` draws the bear from any angle, `Clips` has the animations and `Controller` decides what it does.

## ✧ privacy

it never connects to anything. it only looks at where the pointer is, its buttons and wheel, whether an app is opening, and whether you are taking a screenshot.

## ✧ licence

the **code** is under the [MIT licence](LICENSE). the **character** is not: it belongs to its author, so please don't sell this app or anything made with the bear. treat it with love ♡

---

## en español

holaa! he hecho un osito bebé rosa que vive en tu puntero ✧

gatea detrás de tu cursor, toca lo que pulsas, lleva lo que arrastras, se cuelga de la página cuando haces scroll, se marea si lo agitas, juega con sus cubos mientras se abre una app y, cuando lo dejas tranquilo, se sienta a dibujar en el suelo ( ˘ω˘ )

gratis, sin sonidos y sin internet ♪

**♡ de quién es cada cosa:** la idea original es [cat cursor](https://cat-cursor-xi.vercel.app), de bitan paul ([@bitan_builds](https://x.com/bitan_builds)), ve a verlo! esta es otra versión, con un oso y escrita desde cero. el osito es gloomy bear, un personaje de mori chack (@gloomybearofficial). es un proyecto fan no oficial, sin relación con su autor ni con quien tenga los derechos, y no gana dinero.

**✧ descargar:** está todo en [releases](../../releases/latest).

- **mac** (macOS 14 o posterior): descomprime `Bear-Cursor-Mac-1.20.zip`, mueve **Bear Cursor** a Aplicaciones y ábrelo. la primera vez tu mac lo frenará porque no está notarizado por apple: ve a **Ajustes del Sistema > Privacidad y seguridad**, baja y pulsa **Abrir igualmente**. la versión para mac intel no se ha probado en un intel real.
- **windows** (10 y 11): descomprime `Bear-Cursor-Windows-1.20.zip` y abre **Bear Cursor.exe**. no hay que instalar nada. si windows te avisa, pulsa **Más información > Ejecutar de todas formas**. esta versión es nueva y se ha probado en las máquinas windows de github, todavía no en muchos ordenadores reales: si ves algo raro, cuéntamelo ♡

ábrelo solo si te fías de dónde lo has bajado: todo el código está aquí. trátalo con cariño ♡
