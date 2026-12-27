// The cases of docs/design/lost-part.md: the saved losses (set B) and the 36 planted deaths (set C), each as pages whose last one has the loss.
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core

type Case = { Id: string; Seldom: bool; Creature: bool; Pages: Page list }

let private read (run: string) (key: string) =
    match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
    | Ok found -> found |> Seq.find (fun story -> $"{story.Scenario}/{story.Seed}" = key) |> fun story -> List.ofSeq story.Pages
    | Error error -> failwith error

let private rows file = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, file)) |> Array.map _.Split('\t') |> List.ofArray

let private withArc events (pages: Page list) =
    let last = List.last pages
    List.truncate (pages.Length - 1) pages @ [ { last with Arced = Some((last.Arced |> Option.defaultValue []) @ events) } ]

/// As the plot step does before the part is asked about: the beats lost, then another turning point.
let private lose (pages: Page list) =
    let number = (List.last pages).Number
    let pages = pages |> withArc (StoryArc.lost (Evolve.ofPages pages) |> List.map (fun beat -> BeatGone(beat.Key, number)))
    pages |> withArc (NewTurn.after (Evolve.ofPages pages))

let private isCreature (pages: Page list) =
    match LostPart.wanted pages with
    | Some(_, _, entry) -> entry.Kind = CastCreature
    | None -> false

/// The deaths asked about before in the same story are answered: one a page, each once.
let saved () =
    rows "losses.tsv"
    |> List.mapi (fun index row ->
        let pages = read row[0] row[1] |> List.truncate (int row[2] + 1) |> lose
        { Id = $"b{index + 1}"; Seldom = false; Creature = isCreature pages; Pages = pages })

/// A page written by code on which this person or creature is dead.
let private deathPage (pages: Page list) (id: CharacterId) =
    let world = Evolve.ofPages pages
    let who = world.Characters[id]
    let last = List.last pages
    let words =
        if who.Location = world.PartyLocation then $"{who.Name} fell to the ground and did not move again. {who.Name} was dead."
        else $"Word reached the party that {who.Name} was dead. The body lay at {World.placeName world who.Location}."
    { last with
        Number = last.Number + 1; Input = "We wait and look around."; Actions = []; Rolls = []; Round = None; Defaulted = None; Requested = []; Rejected = []
        Repaired = false; FirstOps = None; FirstRejected = None; Events = [ LifeChanged(id, Dead) ]; Beat = words; Summary = words; Narration = words
        Shot = None; ImagePrompt = None; Image = None; Audio = None; Timings = Map.empty; Asides = None; ChapterTitle = None; Chronicle = None; Plotted = None
        Arced = None; Cast = None; Setting = None; Interpreted = None; Counter = None }

let planted () =
    rows "cases.tsv"
    |> List.mapi (fun index row ->
        let pages = read row[0] row[1] |> List.truncate (int row[2] + 1)
        let pages = pages @ [ deathPage pages (CharacterId row[4]) ] |> lose
        { Id = $"c{index + 1}"; Seldom = index < 12; Creature = isCreature pages; Pages = pages })
