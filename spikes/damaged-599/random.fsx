/// #599: one line of one file of a saved story damaged at random, then the story opened and its next turn begun; none may throw.
/// The stories are written anew from the runs' pages.jsonl into <work folder>; nothing else is written.
/// dotnet fsi -I <folder with the built Server DLLs> spikes/damaged-599/random.fsx <runs folder> <work folder> <stories> <seed> < /dev/null
/// (without that, in the background, fsi may hang before "start").
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Server.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

type Line =
    { Scenario: string
      Seed: int
      Page: Page }

let runs, work, most, seed =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], int fsi.CommandLineArgs[3], int fsi.CommandLineArgs[4]

eprintfn "start"
let rng = Random seed

/// Every whole story of eight pages or more.
let stories =
    Directory.GetDirectories runs
    |> Seq.map (fun folder -> Path.Combine(folder, "pages.jsonl"))
    |> Seq.filter File.Exists
    |> Seq.collect (fun file ->
        File.ReadLines file
        |> Seq.choose (Json.deserialize<Line> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.map (snd >> List.map _.Page))
    |> Seq.filter (fun pages ->
        pages.Length >= 8
        && pages |> List.mapi (fun index page -> page.Number = index) |> List.forall Operators.id)
    |> Seq.toArray

let headerOf (id: string) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = "A saved story"
      Seed = 1UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

let turnBegins (story: Store.Story) =
    StoryView.ofStory story |> ignore
    let world = story.World
    let seen = PlayersView.seen story.Pages "" world
    Slice.playersState seen story.Pages |> ignore
    Slice.planState world story.Pages "" |> ignore
    Slice.resolversState false world story.Pages |> ignore
    Commands.completions seen.World |> ignore
    Commands.ofInput seen.World "/rest" |> ignore

/// What stops the next turn, if anything does.
let stops (work: unit -> Result<unit, string>) =
    try
        match work () with
        | Ok() -> None
        | Error error -> Some("does not open: " + error.Split('\n')[0])
    with error ->
        let place =
            (string error.StackTrace).Split '\n'
            |> Array.tryFind (fun line -> line.Contains "RPGGen")
            |> Option.defaultValue ""

        Some $"{error.GetType().Name} {place.Trim()}"

let tell (name: string) (outcomes: string option list) =
    printfn "%-44s %5d tried, %4d stopped" name outcomes.Length (outcomes |> List.choose Operators.id |> List.length)

    outcomes
    |> List.choose Operators.id
    |> List.countBy Operators.id
    |> List.sortByDescending snd
    |> List.truncate 5
    |> List.iter (fun (what, count) -> printfn "    %4d %s" count what)

let must (result: Result<'a, string>) =
    match result with
    | Ok value -> value
    | Error error -> failwith error

/// A story folder as play leaves it: each page's records in their own files.
let write (root: Store.StoriesRoot) (id: string) (pages: Page list) =
    Store.create root (headerOf id) |> must

    for page in pages do
        let number = page.Number

        { page with
            Image = None
            Audio = None
            Arced = None
            Plotted = None
            Chronicle = None
            Counter = None
            Asides = None }
        |> Store.append root id
        |> must

        page.Plotted
        |> Option.iter (fun notebook ->
            Store.appendPlot root id number notebook (page.Arced |> Option.defaultValue []) |> must)

        page.Chronicle |> Option.iter (Store.appendChronicle root id number >> must)

        for aside in page.Asides |> Option.defaultValue [] do
            Store.appendAside root id number aside |> must

        for entry in page.Counter |> Option.defaultValue [] do
            Store.appendCounter root id number entry |> must

        Store.appendPicture
            root
            id
            { Number = number
              Image = $"pages/{number}.png"
              ImagePrompt = "a cove"
              Timings = Map.empty }
        |> must

        Store.appendVoice
            root
            id
            { Number = number
              Audio = Store.voicePath number
              Sentences = 3
              Seconds = 9.0
              Timings = Map.empty }
        |> must

        Store.appendCall
            root
            id
            { Number = number
              Run = "run"
              Stage = "narrate"
              Started = DateTimeOffset.UnixEpoch
              Seconds = 1.0
              Trace = "trace"
              Span = "span"
              Question = None
              Odds = None
              Failed = None
              Spoiler = None }
        |> must

let nuls (line: string) = String('\000', line.Length)

/// One bit of the line turned, as a fault of the memory leaves it.
let turned (line: string) =
    let bytes = Text.Encoding.UTF8.GetBytes line
    let at = rng.Next bytes.Length
    bytes[at] <- bytes[at] ^^^ (1uy <<< rng.Next 7)
    Text.Encoding.UTF8.GetString bytes

let harms: (string * (string -> string option)) list =
    [ "cut short", (fun line -> Some(line.Substring(0, rng.Next line.Length)))
      "NULs", nuls >> Some
      "gone", (fun _ -> None)
      "a bit turned", turned >> Some ]

let files =
    [ "counter.jsonl"
      "asides.jsonl"
      "pages.jsonl"
      "notebook.jsonl"
      "chronicle.jsonl"
      "pictures.jsonl"
      "voice.jsonl"
      "calls.jsonl" ]

printfn "%d whole stories" stories.Length
let root = Store.StoriesRoot work

let outcomes =
    [ for index, pages in rng.GetItems(stories, most) |> Array.indexed do
          let id = $"random-{seed}-{index}"
          write root id pages
          let folder = Store.folder root id

          for file in files do
              let path = Path.Combine(folder, file)

              if File.Exists path then
                  let whole = File.ReadAllText path
                  let before = Directory.GetFiles folder |> Array.map (fun file -> file, File.ReadAllBytes file)
                  let lines = whole.TrimEnd('\n').Split '\n'

                  for name, harm in harms do
                      // The opening page is told of apart: such a story can be read and not played.
                      let first = if file = "pages.jsonl" then 1 else 0
                      let at = rng.Next(first, lines.Length)

                      lines
                      |> Array.mapi (fun index line -> if index = at then harm line else Some line)
                      |> Array.choose Operators.id
                      |> Array.map (fun line -> line + "\n")
                      |> String.concat ""
                      |> fun text -> File.WriteAllText(path, text)

                      let outcome =
                          stops (fun () ->
                              Store.loadTold ignore root id
                              |> Result.bind (fun (story, _) ->
                                  turnBegins story

                                  Store.append
                                      root
                                      id
                                      { List.last pages with
                                          Number = pages.Length }))

                      for file, bytes in before do
                          File.WriteAllBytes(file, bytes)

                      yield (file, name), outcome

                  File.WriteAllText(path, whole) ]

for (file, name), told in outcomes |> List.groupBy fst do
    tell $"{file}, {name}" (told |> List.map snd)

/// Each notebook line whose arc made a place or a person, lost, at the story's end; and each page after a fight's.
let without (number: int) (change: Page -> Page) (pages: Page list) =
    pages |> List.map (fun page -> if page.Number = number then change page else page)

let isMaker (event: Event) = event.IsLocationCreated || event.IsCharacterCreated

let arcsLost (mend: Page list -> Page list) =
    [ for pages in stories do
          for page in pages |> List.truncate (pages.Length - 1) do
              if page.Arced |> Option.exists (List.exists isMaker) then
                  yield
                      stops (fun () ->
                          turnBegins
                              { Header = headerOf "x"
                                Pages =
                                  mend (
                                      without
                                          page.Number
                                          (fun page ->
                                              { page with
                                                  Arced = None
                                                  Plotted = None })
                                          pages
                                  ) }

                          Ok()) ]

tell "every arc's line lost, no stand-ins" (arcsLost Operators.id)
tell "every arc's line lost, as loaded" (arcsLost (LostPages.fill (fun _ -> false)))

/// Each page that ended a fight, lost: is the fight on at the end where it was not?
let fightsLost =
    [ for pages in stories do
          for page in pages |> List.truncate (pages.Length - 1) do
              if page.Events |> List.exists _.IsFightEnded && page.Number > 0 then
                  let lost = without page.Number (fun page -> { page with Events = []; Round = None }) pages

                  let isOn (pages: Page list) =
                      (pages |> List.truncate (page.Number + 2) |> Evolve.ofPages).Combat.IsSome

                  yield isOn pages, isOn lost, isOn (LostPages.fill (fun other -> other.Number = page.Number) lost) ]

printfn
    "pages that ended a fight, lost: %d; the fight wrongly on or off after the next page: %d without the mend, %d with it"
    fightsLost.Length
    (fightsLost |> List.filter (fun (whole, lost, _) -> whole <> lost) |> List.length)
    (fightsLost |> List.filter (fun (whole, _, mended) -> whole <> mended) |> List.length)
