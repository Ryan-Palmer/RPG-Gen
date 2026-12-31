# RPGGen

A fantasy storybook that you write by playing.

You type what your party does. The game rolls the dice by the D&D rules, a storyteller writes the page, an illustrator draws it, and a voice reads it aloud. Turn by turn, your game becomes a book.

![A page of The Silver Compass: Mira and Bram on a rainy beach, with two failed dice rolls and the story beside the picture](docs/showcase/shots/spread-compass-woods-3.jpg)

Everything runs on one PC, with no online service. For a longer look, see the [illustrated tour (PDF)](docs/showcase/RPGGen-showcase.pdf).

## What you can do

- **Play in plain English.** "Bram holds the door while Mira searches the desk." The game works out who does what, and what needs a roll.
- **Play by real rules.** There are twelve classes, about 180 spells, conditions, death saves, gold and experience, all from the D&D System Reference Document.
- **Meet people.** Talk, trade at a shop's counter, or ask somebody to join the party.
- **Travel by the map.** It uncovers as you explore. Press a place you know, and the road there takes its time and may hold trouble.
- **Follow your quests.** The book keeps your jobs, your journal and the people you have met. Each story has three acts, and what the heroes do moves it on.
- **Fight.** Each page is one round, in initiative order, and the story follows the dice.
- **Ask the DM.** Begin with /ask to put a question about the story or the rules. No time passes. A slash alone lists the other commands.
- **Change your mind.** Turn back through the pages, tear out the last one, or branch the story from any page and tell it another way.
- **Start your own tale.** Pick a ready-made story, let the book surprise you with a new land, or make your own world, art style and party of one to four heroes. Or go on to the next book with the heroes who lived.
- **Keep your heroes.** Save a character in the library, and bring them into another story.
- **Keep the book.** Bind the tale at any point, to print it or save it as a PDF.

| A round of a fight | The party |
|---|---|
| ![Round 2 against two wolves: the picture, the order of battle, the dice and the story](docs/showcase/shots/fight-round-2-full.jpg) | ![The party page: Mira and Bram with their portraits, abilities, hit points and gear](docs/showcase/shots/panel-party.jpg) |

## How it works

AI models write well but keep poor records, so the code keeps the records. Every wound, coin, door and promise is an event in the story's log, and the rules code rolls every die and checks every change. The language model only picks from short lists, answers small questions and writes the prose.

| Part | What it uses |
|---|---|
| Game rules, story engine and server | F# on .NET 11, Giraffe, Microsoft Agent Framework |
| Words | Gemma 4 26B in [LM Studio](https://lmstudio.ai) |
| Pictures | FLUX.3 klein in [ComfyUI](https://github.com/comfyanonymous/ComfyUI) |
| Voice | VoxCPM2, in a small Python service |
| The book | Plain web page in TypeScript |

Changes to how the models are used are tested on frozen sets of stories and questions before they go in. [docs/evals.md](docs/evals.md) explains how.

## Try it without a graphics card

The test mode plays a short scripted story, with no AI models. You need the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/RPGGen.Server -- --urls http://127.0.0.1:5081 --fake
```

Then open <http://127.0.0.1:5081>.

## Play the full game

The full game is built for, and only tested on, one Windows PC with an RTX 5090 (32 GB). It aims to use about 30 GB of graphics memory. LM Studio, ComfyUI and the voice service each need their own setup and models, and the paths in the scripts are for that PC, so expect to change them. [CLAUDE.md](CLAUDE.md) lists the services, ports and commands.

```powershell
pwsh -File scripts/dev.ps1 up
```

This one command starts whatever is not running yet. From a cold start it takes a few minutes. When it is done, open <http://127.0.0.1:5080>.

- **Something did not start?** The last lines say what, and what to do. Pictures and voice are optional: without them, the pages are text only.
- **A game is running?** Close it first. The language model needs about 16 GB of the graphics card, and is not loaded while the card is taken.
- **What is running now?** `pwsh -File scripts/dev.ps1 status`
- **Done for the evening?** `pwsh -File scripts/dev.ps1 down` stops what the first command started.

## Find your way around

| Folder | What is in it |
|---|---|
| `src/` | The rules (`Core`), the story engine (`Engine`), the server and the test tools (`Eval`) |
| `web/` | The book |
| `voice/` | The voice service |
| `tests/`, `evals/` | Tests, and the frozen sets for measuring the models |
| `docs/` | The [plan](docs/PLAN.md), the [decisions](docs/DECISIONS.md) and the design notes |
| `v1/` | The first proof of concept, kept for reference |

Ideas and open work are in the [issues](https://github.com/Ryan-Palmer/RPG-Gen/issues).

## Credits

This work includes material from the System Reference Document 5.2.1 ("SRD 5.2.1") by Wizards of the Coast LLC, available at <https://www.dndbeyond.com/srd>. The SRD 5.2.1 is licensed under the Creative Commons Attribution 4.0 International License, available at <https://creativecommons.org/licenses/by/4.0/legalcode>.

The screenshots are from December 2026. The fight page comes from the test mode, so its words are a stand-in.
