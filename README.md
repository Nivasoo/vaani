<div align="center">

![Vaani's orb: nearby, listening, working, speaking](docs/orb.png)

# Vaani · वाणी

**Run your Windows laptop by talking to it, in Hindi, Marathi or English.**

An open-source voice agent for Windows, in the spirit of OpenAI's Skydive. Made in Nagpur by [KK15 AI Technology](https://www.kk15aitechnologypvt.com).

</div>

Say *"Task Manager बंद कर दो"*, *"अरिजीत का नया गाना चलाओ"* or *"20 मिनट बाद चाय याद दिलाना"*. Vaani looks at the screen, does the work, checks that it really happened, and answers in one short sentence.

## What makes it different

- **It listens only to its owner.** Five sentences teach it your voice. The check runs on your laptop, before any sound leaves it.
- **It is light.** No Electron, no Python, no GPU. It builds itself in seconds with the C# compiler that is already in Windows.
- **It works without asking**, except for the few things that cannot be undone.
- **It takes orders from your phone** through your own private Telegram bot, by text or voice note.
- **It needs no key.** Everyday commands are understood on the laptop itself, without any AI service or daily limit. For harder requests it can use your own Claude Code, or Gemini if you prefer.

## Install

Windows 10 or 11, 64-bit.

1. Download the [ZIP](https://github.com/Nivasoo/vaani/archive/refs/heads/main.zip) and choose **Extract All**.
2. Run `INSTALL.bat`. It fetches about 330 MB of speech files from their official homes, checks each one, and builds the app. The build is not signed, so Windows may show a warning; the whole source is here to read.
3. Read five sentences aloud so she learns your voice.
4. Click the orb or press **Ctrl+Alt+Space**, and talk.

**Esc** stops the current job. Moving the mouse stops it too. **Ctrl+Alt+Q** quits. Right-click the orb for the menu.

## Who does the thinking

| | Needs | Good for |
|---|---|---|
| **The laptop itself** | nothing | apps, windows, tabs, volume, brightness, scrolling, YouTube, search, reminders, Wi-Fi, status |
| **Claude Code** (default for the rest) | [Claude Code](https://code.claude.com/docs/en/setup) installed and signed in by you, on your own plan | anything in your own words, long jobs, your Claude skills |
| **Gemini Live** (menu) | your own key | live spoken conversation |

Vaani starts your own unmodified `claude` program and gives it her laptop tools through a local MCP server. She never sees, asks for or stores your Claude sign-in. Your plan's usage limits apply. Her runs always go straight to Anthropic, even if your other uses of `claude` go through a gateway or router. Claude gets no shell from her and can write files only in `Documents\Vaani`. If you ship a product built on this, read Anthropic's [terms for Claude Code](https://code.claude.com/docs/en/legal-and-compliance) first.

**Claude can use Vaani too.** Tick "Claude ऐप को मेरे हाथ दो" in the menu and open the `Vaani.mcpb` file she makes. The Claude desktop app can then open your browser, click, type, read windows and handle files through her, under the same rules, and Esc stops it. It is off until you turn it on. For Claude Code: `claude mcp add --scope user vaani -- "%LOCALAPPDATA%\Programs\Vaani\Vaani.exe" --mcp app`.

Say "वाणी" at the start of a request that is not an everyday command. Without it, other talk stays on the laptop and is dropped. For half a minute after she answers you can go on without her name.

## What it can do

| | |
|---|---|
| **Apps and windows** | open, close (and check), arrange side by side, list, read the text of a window |
| **Screen** | click by name or place, type in any language, shortcuts, scroll, save a picture |
| **Laptop** | volume, brightness, Wi-Fi switching with automatic way back, settings pages, battery and memory status, lock, restart |
| **Files** | find, open, new folder, notes, move to the Recycle Bin |
| **Web** | open pages, Google Search for fresh facts, play on YouTube, WhatsApp messages |
| **Mind** | remembers facts and routines, reminders, a stronger model for planning, 25 skill cards |

**Skill cards** are short text files in [`skills/`](skills), one per app. Adding one is the easiest way to help: write the exact steps and shortcuts, keep it under 2,500 characters, and open a pull request.

## Safety

- Asks first: paying, buying, uninstalling, permanent deletion, restart, command windows, running downloaded programs. Turn on a setting to be asked before sending and posting as well.
- Never types passwords, OTPs or card numbers.
- Windows whose title looks like a bank, UPI, password or key file are painted black before a picture is sent, and cannot be clicked. This goes by the title, so close such windows anyway.
- Text on the screen is treated as information, not as orders. No AI follows that rule perfectly; watch it with anything important.
- Keys, memory and voice print are encrypted for your Windows account.
- Programs that run as administrator, such as Task Manager, are out of reach unless you turn on a [small helper](helper/Helper.cs) that can only close, minimize or maximize a window.

**What leaves your laptop:** your voice stays on it. With Claude Code, the text of a request and the pictures Claude asks for go to Anthropic under your own account. Only if you choose Gemini do your voice and screen go to Google, which may use them to improve its products on the free tier. Phone commands and replies pass through Telegram.

## How well does it know the owner?

Measured with `tests/VoiceTest.cs` on 20 public recordings of 7 people, not in Hindi:

| | Owner heard | Others let through |
|---|---|---|
| Full sentence | 18 of 18 | 5 of 286 |
| 1.5 seconds | 18 of 18 | 0 of 286 |
| 0.8 seconds | 16 of 18 | 0 of 286 |
| Full sentence, strong noise (6 dB) | 18 of 18 | 5 of 286 |

Those numbers are for a limit of 0.35. In daily use on a real laptop the owner was sometimes refused, so the limit is now 0.28 (about 1 to 4 percent of short pieces from other people pass) and 0.20 for 45 seconds after the owner was heard. If she still refuses you, click the message beside the orb: she learns that voice too.

It is a filter, not a lock. A recording of the owner's voice will pass.

## How well does it hear Hindi?

40 short commands spoken by two synthetic voices, on every push. In the last runs 32 to 35 led to the right action and nearly all the rest to none. One run read "the other Wi-Fi" as a network name, now fixed. English app names in very short sentences are the weak spot ("क्रोम खोलो"). Real voices and rooms will differ.

## Known limits

- Without Gemini she hears Hindi best. Marathi and English spoken commands are less reliable; typed ones work.
- Her voice is a synthetic one made on the laptop; choose from five in the menu, or the voice of Windows.
- Phone voice notes need Gemini. Typed phone commands do not.
- The listening model uses about 250 MB of memory and leaves after three quiet minutes.

- Young project, tested on one laptop so far. Main screen only.
- She cannot be interrupted by voice while speaking unless you wear headphones and say so in the menu. Esc always works.
- Canvas apps such as Canva are clicked by position, which is less exact.
- Nothing works while the laptop is asleep, locked or offline.

## Build and test

`INSTALL.bat` builds. `SELFTEST.bat` opens and closes real apps and prints the result. The tests in `tests/` run on every push.

## Credits

Built on [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx), [ONNX Runtime](https://github.com/microsoft/onnxruntime), [Silero VAD](https://github.com/snakers4/silero-vad) and [WeSpeaker](https://github.com/wenet-e2e/wespeaker). Hindi hearing is [IndicConformer](https://huggingface.co/daxpatel235/sherpa-onnx-indicconformer-hi-ctc-int8) by AI4Bharat, IIT Madras. Her voice is [Supertonic 3](https://huggingface.co/Supertone/supertonic-3) by Supertone, under the Open RAIL-M licence, whose use rules apply to you as well. Ideas came from [DeskDive](https://github.com/lymvista/DeskDive), [Jiwa](https://github.com/AryaBandhu/jiwa), [Opensky](https://github.com/saadkamal/opensky) and [OpenUltron](https://github.com/codeWithNitish01/OpenUltron). Not affiliated with OpenAI, Google or Anthropic.

[MIT License](LICENSE) © 2026 Prashik Milind Bansod, KK15 AI Technology Pvt. Ltd.
