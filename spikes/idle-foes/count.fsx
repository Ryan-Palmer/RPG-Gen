// Hostile people who stand beside the party with no fight: for how long, why nothing happens, how it ends, and what the pages say of
// them (#582). No model. A stay is an unbroken run of pages on which one Hostile, living person is at the party's place, no fight on.
// The rows hold the words of the pages, so their file is not committed.
// dotnet fsi spikes/idle-foes/count.fsx <rows file> <file with a folder of a run or of stories on each line>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The folders come from a file with one on each line: a thousand do not fit on a command line.
let rows, roots = fsi.CommandLineArgs[1], File.ReadAllLines fsi.CommandLineArgs[2] |> List.ofArray

let ofRun (run: string) =
    [ for text in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
          match Json.deserialize<Scorecard.SavedPage> text with
          | Ok saved -> $"{saved.Scenario}-s{saved.Seed}", saved.Page
          | Error _ -> () ]
    |> List.groupBy fst
    |> List.map (fun (story, pages) -> $"{Path.GetFileName run}/{story}", pages |> List.map snd |> List.sortBy _.Number)

let ofFolder (root: string) =
    [ for folder in Directory.GetDirectories root do
          match
              (try
                  Store.loadWith ignore (Store.StoriesRoot root) (Path.GetFileName folder)
               with error ->
                   Error error.Message)
          with
          | Ok story when not story.Pages.IsEmpty -> $"by hand/{Path.GetFileName folder}", story.Pages
          | _ -> () ]

let stories =
    roots
    |> List.collect (fun root ->
        try
            (if File.Exists(Path.Combine(root, "pages.jsonl")) then ofRun root else ofFolder root)
        with _ ->
            [])
    |> List.filter (fun (_, pages) -> pages.Head.Number = 0)
    |> List.distinctBy (fun (_, pages) -> pages |> List.map _.Narration)

let fits (world: World) (foes: Character list) = foes |> List.sumBy Encounter.xp <= Dangers.limit world

/// Why today's rule for dangers does nothing with this foe on the page after `pages`.
let why (pages: Page list) (world: World) (foe: Character) =
    let here = Encounter.foesAt world world.PartyLocation
    let foughtLately = pages |> List.rev |> List.truncate Dangers.restPages |> List.exists _.Round.IsSome

    if World.isBound world foe || Dangers.isHeld foe || World.isCaptive foe then "a prisoner"
    elif not (Dangers.mayThreaten foe) then "hidden or helpless"
    elif Dangers.isCast world foe.Id then
        (if fits world here then "of the plan" else "of the plan, and over the limit")
    elif here |> List.exists (fun other -> Dangers.isCast world other.Id) then "beside one of the plan"
    elif not (fits world [ foe ]) then "alone over the limit"
    elif not (fits world here) then "together over the limit"
    elif not (Dangers.suits world foe.StatBlock) then "a skeleton, casters alone"
    elif foughtLately then "a fight lately"
    elif World.isAtOpenJob world then "at an open job"
    elif StoryArc.closing world || Dangers.heroDown world then "closing, or a hero down"
    elif StoryArc.isSafe world && not (Dangers.mayBegin pages world) then "a safe place"
    else
        match world.Notebook.Danger with
        | Some danger when not danger.Stage.IsOver -> "a danger in play"
        | Some { Stage = DangerStage.Over on } when (List.last pages).Number - on <= Dangers.restPages -> "a danger just over"
        | Some _ -> "asked about again, no threat"
        | None -> "asked about, no threat"

type Stay =
    { Story: string
      Foe: Character
      First: int
      Heroes: int
      Level: int
      Limit: int
      Together: int
      /// What batch 25's rule gives this foe instead of its block, with the budget of a story without a difficulty and of Normal, each
      /// before the chapter's one foe over the budget has come and after.
      Weaker: string option list
      Whys: string list
      Said: (int * string) list
      End: string }

let sentences (name: string) (page: Page) =
    let words = name.Split ' ' |> Array.filter (fun word -> word.Length > 3) |> Array.map _.ToLowerInvariant()

    page.Narration.Split([| ". "; "! "; "? "; "\n" |], System.StringSplitOptions.RemoveEmptyEntries)
    |> Array.filter (fun sentence -> words |> Array.exists (sentence.ToLowerInvariant()).Contains)
    |> String.concat ". "

let staysOf (story: string, pages: Page list) =
    let folded =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

    let states = List.zip pages folded |> List.indexed

    // Many runs go on from stories that were written before a foe could strike (#286). Those pages have some 30 marks each, the
    // later ones 60 and more.
    let isOld (page: Page) = page.Timings.Count < 60

    let idle (world: World) (page: Page) =
        if page.Number = 0 || isOld page || page.Round.IsSome || world.Combat.IsSome then []
        else Encounter.foesAt world world.PartyLocation

    let ends (stay: Stay) (page: Page) (world: World) =
        let foe = world.Characters.TryFind stay.Foe.Id

        if page.Round.IsSome || world.Combat.IsSome then "a fight"
        else
            match foe with
            | None -> "gone"
            | Some foe when foe.Life <> Alive -> "fell"
            | Some foe when foe.Attitude <> Hostile -> $"no longer hostile"
            | Some foe when foe.Location <> world.PartyLocation ->
                (if page.Events |> List.exists _.IsPartyMoved then "the party left" else "the foe left")
            | _ -> "?"

    let still, over =
        ((Map.empty<CharacterId, Stay>, List.empty<Stay>), states)
        ||> List.fold (fun (now, over) (index, (page, world)) ->
            let foes = idle world page
            let ids = foes |> List.map _.Id |> Set.ofList
            let gone, kept = now |> Map.toList |> List.partition (fun (id, _) -> not (ids.Contains id))
            let kept = Map.ofList kept
            let sofar = lazy (pages |> List.truncate (index + 1))

            let next =
                foes
                |> List.fold (fun (stays: Map<CharacterId, Stay>) foe ->
                    let stay =
                        stays.TryFind foe.Id
                        |> Option.defaultWith (fun () ->
                            { Story = story
                              Foe = foe
                              First = page.Number
                              Heroes = (World.heroes world).Length
                              Level = World.heroes world |> List.map _.Level |> List.max
                              Limit = Dangers.limit world
                              Together = 0
                              Weaker =
                                [ for tier in [ High; Moderate ] do
                                      for oneOver in [ true; false ] do
                                          let isIt = foe.Pronouns |> Option.forall _.IsIt
                                          let alone = { world with Characters = world.Characters |> Map.filter (fun id _ -> List.contains id world.Party) }

                                          Encounter.over tier alone foe
                                          |> Option.bind (fun over -> Encounter.standIn oneOver over isIt (defaultArg foe.StatBlock "commoner")) ]
                              Whys = []
                              Said = []
                              End = "the story's last page" })

                    stays.Add(
                        foe.Id,
                        { stay with
                            Foe = foe
                            Together = max stay.Together (foes |> List.sumBy Encounter.xp)
                            Whys = why sofar.Value world foe :: stay.Whys
                            Said = (page.Number, sentences foe.Name page) :: stay.Said }
                    )) kept

            next, (gone |> List.map (fun (_, stay) -> { stay with End = ends stay page world })) @ over)

    over @ (still.Values |> List.ofSeq)

let stays =
    stories
    |> List.collect (fun story ->
        try staysOf story
        with error ->
            eprintfn "%s: %s" (fst story) (error.GetType().Name)
            [])
    // Arms of one experiment go on from the same saved pages.
    |> List.distinctBy (fun stay -> stay.Foe.Name, stay.Said)

let length (stay: Stay) = stay.Whys.Length
let main (stay: Stay) = stay.Whys |> List.countBy id |> List.maxBy snd |> fst
let pagesIn = stories |> List.sumBy (fun (_, pages) -> pages |> List.filter (fun page -> page.Number > 0 && page.Timings.Count >= 60) |> List.length)

printfn "%d stories, %d pages; %d stays of %d foes in %d stories" stories.Length pagesIn stays.Length
    (stays |> List.distinctBy (fun stay -> stay.Story, stay.Foe.Id) |> List.length) (stays |> List.distinctBy _.Story |> List.length)

let table title (group: Stay -> string) =
    printfn "\n%s | stays | 1-2 | 3-4 | 5-9 | 10-19 | 20+ | pages" title
    for key, some in stays |> List.groupBy group |> List.sortByDescending (snd >> List.length) do
        let of' low high = some |> List.filter (fun stay -> length stay >= low && length stay <= high) |> List.length
        printfn "%s | %d | %d | %d | %d | %d | %d | %d" key some.Length (of' 1 2) (of' 3 4) (of' 5 9) (of' 10 19) (of' 20 9999) (some |> List.sumBy length)

table "why, on most pages" main
table "how it ends" _.End
table "block" (fun stay -> stay.Foe.StatBlock |> Option.defaultValue "none")
table "party" (fun stay -> $"{stay.Heroes} heroes, level {stay.Level}, limit {stay.Limit}")

/// One scene that several builds or seeds played counts once: its longest stay.
let scene (stay: Stay) =
    let story = stay.Story.Substring(stay.Story.IndexOf '/' + 1)
    (if stay.Story.StartsWith "by hand" then story else story.Substring(0, max 1 (story.LastIndexOf "-s"))), stay.Foe.Name

let scenes = stays |> List.sortByDescending length |> List.distinctBy scene
printfn "\n%d scenes" scenes.Length

let tableOf title (stays: Stay list) (group: Stay -> string) =
    printfn "\n%s | scenes | 1-4 | 5-9 | 10-19 | 20+" title
    for key, some in stays |> List.groupBy group |> List.sortByDescending (snd >> List.length) do
        let of' low high = some |> List.filter (fun stay -> length stay >= low && length stay <= high) |> List.length
        printfn "%s | %d | %d | %d | %d | %d" key some.Length (of' 1 4) (of' 5 9) (of' 10 19) (of' 20 9999)

tableOf "scenes, why" scenes main
let isLate (stay: Stay) = System.String.CompareOrdinal(stay.Story, "20261229") > 0 && not (stay.Story.StartsWith "by hand")
let late = stays |> List.filter isLate |> List.sortByDescending length |> List.distinctBy scene
tableOf "scenes since 29 December (a foe gives way since #570), why" late main
tableOf "scenes since 29 December, end" late _.End

let long = scenes |> List.filter (fun stay -> length stay >= 8) |> List.sortByDescending length
let silent = long |> List.sumBy (fun stay -> stay.Said |> List.filter (fun (_, said) -> said = "") |> List.length)
printfn "\n%d scenes of eight pages or more, %d pages, %d of them without a word of the foe" long.Length (long |> List.sumBy length) silent

File.WriteAllLines(
    rows,
    [ for stay in long do
          let whys = stay.Whys |> List.countBy id |> List.map (fun (why, count) -> $"{why} {count}") |> String.concat ", "
          $"""=== {length stay} pages from p{stay.First} | {stay.Story} | {stay.Foe.Name} | {stay.Foe.StatBlock} {Encounter.xp stay.Foe} XP, together {stay.Together}, limit {stay.Limit} | {whys} | ends: {stay.End}"""
          for number, said in List.rev stay.Said do
              $"  p{number}: {said}" ]
)

// ---------- the limit ----------
let heavy = scenes |> List.filter (fun stay -> stay.Whys |> List.exists _.Contains("over the limit"))
printfn "\n%d scenes with a page over the limit; alone over it: %d" heavy.Length (heavy |> List.filter (fun stay -> Encounter.xp stay.Foe > stay.Limit) |> List.length)
for block, some in heavy |> List.filter (fun stay -> Encounter.xp stay.Foe > stay.Limit) |> List.countBy (fun stay -> stay.Foe.StatBlock, stay.Weaker) |> List.sortByDescending snd |> List.map (fun (key, count) -> key, count) do
    printfn "%d | %A | now %A" some (fst block) (snd block |> List.map (Option.defaultValue "-"))
printfn "within twice the limit (the whole Low budget): %d of %d" (heavy |> List.filter (fun stay -> stay.Together <= 2 * stay.Limit) |> List.length) heavy.Length

// ---------- a foe of whom the page says nothing ----------
/// For `quiet` pages in a row without a word of the foe: how many such stays, and in how many the page speaks of them again.
for quiet in 2..6 do
    let judged =
        scenes
        |> List.choose (fun stay ->
            let said = stay.Said |> List.rev |> List.map (fun (_, words) -> words <> "")
            said |> List.windowed quiet |> List.tryFindIndex (List.forall not) |> Option.map (fun index -> stay, said |> List.skip (index + quiet) |> List.contains true))
    printfn "%d quiet pages in a row: %d scenes, spoken of again in %d, a fight after it in %d (of them never spoken of again: %d)" quiet judged.Length
        (judged |> List.filter snd |> List.length) (judged |> List.filter (fun (stay, _) -> stay.End = "a fight") |> List.length)
        (judged |> List.filter (fun (stay, again) -> stay.End = "a fight" && not again) |> List.length)
