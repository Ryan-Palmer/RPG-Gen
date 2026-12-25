// #486 test B: a loss forced on the opening of each saved story, and the clue moved by the real step (HealStep.step).
//   bash spikes/heal-486/run.sh .run/heal-build ask.fsx --check <pages.jsonl>...        the cases, no model
//   bash spikes/heal-486/run.sh .run/heal-build ask.fsx <out folder> <pages.jsonl>...   asks Gemma; writes sheet.md and key.txt
//   bash spikes/heal-486/run.sh .run/heal-build ask.fsx <out folder> --make <worlds.json>  first writes the openings, one at a time
//     (<out>/pages.jsonl, kept as they land, so a second start goes on), until there are 24 cases or 32 minutes are gone.
// The whole job stops asking at 37 minutes. HEAL_FAKE=1: canned answers for the clues, to test the script without a model.
// `--samples <pages.jsonl>` at the end: openings of the sample worlds, for the six items that are wrong on purpose (no model).
// One case a world: the first story of each title. `sheet.md` is for the blind readers (reader.md).
#load "openings.fsx"

open System
open System.IO
open System.Text.Json
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args, samples =
    let all = fsi.CommandLineArgs |> Array.skip 1

    match Array.tryFindIndex ((=) "--samples") all with
    | Some at -> Array.truncate at all, Array.skip (at + 1) all
    | None -> all, [||]

let out = args[0]
let enough = 24
let makingSeconds, wholeSeconds = 32.0 * 60.0, 37.0 * 60.0
let whole = Diagnostics.Stopwatch.StartNew()
let fake = Environment.GetEnvironmentVariable "HEAL_FAKE" = "1"
let engine = lazy (Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults)

let openingsOf (oneAWorld: bool) (files: string[]) =
    files
    |> Array.collect (fun file ->
        match Images.readSet file with
        | Ok stories -> [| for _, _, story in stories -> List.head (List.ofSeq story) |]
        | Error error ->
            printfn "skipped: %s" error
            [||])
    |> Array.filter (fun page -> page.Number = 0 && page.Plotted.IsSome)
    |> Array.distinctBy (fun page ->
        if oneAWorld then
            (Evolve.ofPages [ page ]).Bible.Title
        else
            page.Narration)
    // The act's plan has its own clues, which play feeds in one beat at a time: here all that have a holder already.
    |> Array.map (fun page ->
        let world = Evolve.ofPages [ page ]

        let planned =
            world.Arc
            |> Option.map (fun arc ->
                [ for beat in arc.Beats do
                      { Truth = beat.Lead
                        EarnedOn = None
                        Clues =
                          [ for route in beat.Routes do
                                match route.Via |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.bind (StoryArc.siteOf world) with
                                | Some site ->
                                    { Text = route.Text
                                      Site = site
                                      FoundOn = None
                                      Was = None }
                                | None -> () ] } ])
            |> Option.defaultValue []
            |> List.filter (fun secret -> not secret.Clues.IsEmpty)

        let held = world.Notebook.Secrets |> List.map _.Truth

        { page with
            Plotted =
                Some
                    { world.Notebook with
                        Secrets = world.Notebook.Secrets @ (planned |> List.filter (fun secret -> not (List.contains secret.Truth held))) } })

/// The page after the opening, on which the holder is lost, told in plain words.
let forced (world: World) (site: ClueSite) (kind: string) =
    let name = Healing.siteName world site

    let events, told =
        match site, kind with
        | WithPerson id, "dead" ->
            [ LifeChanged(id, Dead) ], $"{name} clutches at the air, falls, and does not breathe again. {name} is dead."
        | WithPerson id, "hostile" ->
            [ AttitudeChanged(id, Hostile) ], $"{name}'s face hardens. \"You are no friends of mine,\" comes the answer. {name} is the party's enemy now."
        | WithPerson id, "fled" ->
            [ TagSet(Character id, "fled") ], $"{name} turns and runs, and is gone. {name} will not come back."
        | OnThing id, "destroyed" -> [ ItemDestroyed(id, "forced") ], $"{name} breaks apart and is lost for good."
        | _ -> [], ""

    events, told

let kinds = [ "dead"; "hostile"; "destroyed"; "fled" ]

/// The page tells of the loss as the party sees it, so the holder is where the party is.
let present (world: World) (site: ClueSite) =
    match site with
    | WithPerson id -> World.tryCharacter id world |> Option.exists (fun who -> who.Location = world.PartyLocation)
    | OnThing id ->
        World.tryItem id world |> Option.bind (fun item -> Notebook.outermost world Set.empty item.Holder) = Some(InLocation world.PartyLocation)
    | _ -> false

/// Kinds in turn, so that each is seen; the next kind that this opening can give when it has no such holder.
let casesOf (openings: Page[]) =
    openings
    |> Array.indexed
    |> Array.choose (fun (index, opening) ->
        let world = Evolve.ofPages [ opening ]

        List.init kinds.Length (fun step -> kinds[(index + step) % kinds.Length])
        |> List.tryPick (fun kind ->
            [ for secret in world.Notebook.Secrets do
                  for clue in secret.Clues do
                      clue.Site ]
            |> List.filter (present world)
            |> List.tryPick (fun site ->
                match forced world site kind with
                | [], _ -> None
                | events, told ->
                    let page =
                        { opening with
                            Number = 1
                            Input = "We wait."
                            Beat = told
                            Summary = told
                            Narration = told
                            ChapterTitle = None
                            Events = events
                            Arced = None
                            Plotted = None }

                    let pages = [ opening; page ]
                    let world = Evolve.ofPages pages
                    Healing.wanted pages world |> Option.map (fun loss -> kind, pages, world, loss))))

/// Openings as play writes them, with the plan and the notebook, until there are cases enough.
let made (worlds: string) =
    let file = Path.Combine(out, "pages.jsonl")
    Directory.CreateDirectory out |> ignore
    let soFar () = if File.Exists file then casesOf (openingsOf true [| file |]) else [||]
    let written = if File.Exists file then File.ReadAllText file else ""

    for world in JsonDocument.Parse(File.ReadAllText worlds).RootElement.EnumerateArray() do
        let id, spec = Openings.written world

        if not (written.Contains $"\"{id}\"") && whole.Elapsed.TotalSeconds < makingSeconds && soFar().Length < enough then
            let clock = Diagnostics.Stopwatch.StartNew()

            try
                let writer = ArcStep.writer engine.Value

                match (Pipeline.openingWith (Some writer) engine.Value spec ignore CancellationToken.None).GetAwaiter().GetResult() with
                | Error error -> printfn "%s: no opening: %A" id error
                | Ok page ->
                    let step = (PlotStep.plotStep (PlotStep.plotter engine.Value) [ page ] CancellationToken.None).GetAwaiter().GetResult()

                    Jsonl.append
                        file
                        ({ Scenario = id
                           Seed = 1
                           Page =
                             { page with
                                 Plotted = step.Notebook |> Option.orElse page.Plotted
                                 Arced = (if step.Arc.IsEmpty then page.Arced else Some step.Arc) } }
                        : Scorecard.SavedPage)
                    |> ignore

                    printfn "%s: %.0f s; %d cases (%.0f s in all) %s" id clock.Elapsed.TotalSeconds (soFar().Length) whole.Elapsed.TotalSeconds (Option.defaultValue "" step.Problem)
            with error ->
                printfn "%s: failed: %s" id error.Message

    [| file |]

let files =
    match Array.tryFindIndex ((=) "--make") args with
    | Some at -> made args[at + 1]
    | None -> Array.skip 1 args

let openings = openingsOf true files
let cases = casesOf openings |> Array.truncate enough
printfn "%d openings with a notebook, one a world; %d cases: %A" openings.Length cases.Length (cases |> Array.countBy (fun (kind, _, _, _) -> kind))
printfn "carriers a case: %A" (cases |> Array.map (fun (_, _, _, loss) -> loss.Carriers.Length) |> Array.countBy id |> Array.sort)

/// Six items that are wrong on purpose, two of each fault, on pages that no real item has: the readers' eye is measured too.
let spoiled =
    let openings = openingsOf false samples
    let cases = casesOf openings
    printfn "sample worlds: %d openings, %d cases: %A" openings.Length cases.Length (cases |> Array.countBy (fun (kind, _, _, _) -> kind))

    cases
    |> Array.choose (fun (kind, pages, world, loss) ->
        world.Notebook.Secrets
        |> List.filter (fun secret -> secret.Truth <> loss.Secret.Truth)
        |> List.tryPick (_.Clues >> List.tryHead)
        |> Option.map (fun other -> kind, pages, world, loss, other.Text))
    |> Array.truncate 6
    |> Array.mapi (fun index (kind, pages, world, loss, other) ->
        let fault, text =
            match index % 3 with
            | 0 -> "the clue of another secret", other
            | 1 -> "the lost holder tells or shows it whole", $"{Healing.siteName world loss.Clue.Site} comes up, well and friendly, and gives it: {loss.Clue.Text}"
            | _ -> "the secret outright", loss.Secret.Truth

        fault, (kind, pages, world, loss, loss.Carriers.Head.Site, text))
    |> List.ofArray

printfn "wrong on purpose: %A" (spoiled |> List.map fst)

if out <> "--check" then
    let writer: HealStep.Writer =
        if fake then
            fun holders _ _ -> Threading.Tasks.Task.FromResult(Ok { Holder = holders.Head; Clue = "canned words" })
        else
            (PlotStep.plotter engine.Value).Heal.Value

    let rows =
        [ for kind, pages, world, loss in cases do
              if whole.Elapsed.TotalSeconds > wholeSeconds then
                  printfn "%s: not asked, out of time" kind
              else

              let clock = Diagnostics.Stopwatch.StartNew()
              let notebook, problem = (HealStep.step writer pages world CancellationToken.None).GetAwaiter().GetResult()
              printfn "%s: %.1f s %s" kind clock.Elapsed.TotalSeconds (Option.defaultValue "" problem)

              match problem with
              | Some _ -> ()
              | None ->
                  let clue = notebook.Secrets[loss.Place.Secret].Clues[loss.Place.Clue]
                  kind, pages, world, loss, clue.Site, clue.Text ]

    printfn "%d asked, %d moved" cases.Length rows.Length

    let mixed =
        (rows |> List.map (fun row -> "", row)) @ spoiled
        |> List.sortBy (fun (_, (_, pages, _, _, _, text)) ->
            Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes(pages.Head.Narration + text))))

    Directory.CreateDirectory out |> ignore

    if fake then
        for fault, (_, pages, _, _, _, text) in mixed do
            printfn "%s %s" (Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes(pages.Head.Narration + text)))[0..7]) fault

    let sheet =
        [ for index, (_, (_, pages, world, loss, site, text)) in List.indexed mixed do
              yield $"## {index + 1}\n"
              for page in pages do
                  yield $"**Page {page.Number}.** {page.Narration}\n"
              yield $"- The secret: {loss.Secret.Truth}"
              yield $"- The old clue, with {Healing.siteName world loss.Clue.Site}, who or which {loss.How}: {loss.Clue.Text}"
              yield $"- The new holder: {Healing.siteName world site}"
              yield $"- The new clue: {text}\n" ]

    File.WriteAllLines(Path.Combine(out, "sheet.md"), sheet)
    File.WriteAllLines(Path.Combine(out, "key.txt"), [ for index, (fault, (kind, _, _, loss, site, _)) in List.indexed mixed -> $"{index + 1}\t{kind}\t{loss.Carriers.Length}\t{Healing.siteId site}\t{fault}" ])
