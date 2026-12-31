/// #599: what one page that is lost out of the middle does to the rest of its story. Reads saved stories, writes nothing.
/// dotnet fsi -I <folder with the built Server DLLs> spikes/damaged-599/lost.fsx <folder of stories or of runs> <most stories> [bare]
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Server.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let root, most = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]

let stories =
    Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.choose (fun file ->
        let folder = Path.GetDirectoryName file |> string

        Store.loadWith
            ignore
            (Store.StoriesRoot(Path.GetDirectoryName folder |> string))
            (Path.GetFileName folder |> string)
        |> Result.toOption)
    |> Seq.filter (fun story -> story.Pages.Length >= 8)
    |> Seq.truncate most
    |> Seq.toList

/// `bare`: without the stand-ins (LostPages) for what only the lost page made.
let isBare = fsi.CommandLineArgs.Length > 3 && fsi.CommandLineArgs[3] = "bare"

let lose (number: int) (pages: Page list) =
    pages
    |> List.map (fun page ->
        if page.Number <> number then
            page
        else
            { page with
                Input = ""
                Actions = []
                Rolls = []
                Round = None
                Requested = []
                Events = []
                Summary = ""
                Narration = "" })
    |> if isBare then id else LostPages.fill (fun page -> page.Number = number)

type Outcome =
    { Unsound: int
      Elsewhere: bool
      People: int
      Party: int
      Fighting: bool }

/// What a turn after `pages` begins with: the state sent to the model, the commands on offer, and the map.
let turnBegins (pages: Page list) =
    let world = Evolve.ofPages pages
    let seen = PlayersView.seen pages "" world
    Slice.playersState seen pages |> ignore
    Slice.planState world pages "" |> ignore
    Slice.resolversState false world pages |> ignore
    Commands.completions seen.World |> ignore
    Commands.ofInput seen.World "/rest" |> ignore

/// The turn after each page from the lost one on: what stops it.
let stopped (number: int) (pages: Page list) =
    [ for last in List.distinct [ min (number + 1) (pages.Length - 1); pages.Length - 1 ] do
          try
              turnBegins (List.truncate (last + 1) pages)
          with error ->
              let place =
                  (string error.StackTrace).Split '\n'
                  |> Array.tryFind (fun line -> line.Contains "RPGGen")
                  |> Option.defaultValue ""

              $"{error.GetType().Name} {place.Trim()}" ]

let cases: (int * int * Result<Outcome, string>) list =
    [ for story in stories do
          for page in story.Pages do
              let pages = lose page.Number story.Pages

              let outcome =
                  try
                      let world = Evolve.ofPages pages
                      RPGGen.Server.StoryView.ofStory { story with Pages = pages } |> ignore
                      let was = story.World

                      Ok
                          { Unsound = (Invariants.check world world).Length - (Invariants.check was was).Length
                            Elsewhere = world.PartyLocation <> was.PartyLocation
                            People = was.Characters.Count - world.Characters.Count
                            Party = was.Party.Length - world.Party.Length
                            Fighting = world.Combat.IsSome <> was.Combat.IsSome }
                  with error ->
                      Error(error.GetType().Name + ": " + error.Message.Split('\n')[0])

              page.Number, story.Pages.Length, outcome ]

let share name (chosen: 'a -> bool) (items: 'a list) =
    printfn "  %-46s %5d of %d" name (items |> List.filter chosen |> List.length) items.Length

printfn "%d stories, %d lost pages" stories.Length cases.Length

for name, wanted in [ "the opening page", (fun number -> number = 0); "a later page", (fun number -> number > 0) ] do
    let chosen =
        cases
        |> List.filter (fun (number, _, _) -> wanted number)
        |> List.map (fun (_, _, outcome) -> outcome)

    printfn "%s" name
    share "does not open" (fun (outcome: Result<Outcome, string>) -> outcome.IsError) chosen
    let opened = chosen |> List.choose Result.toOption
    share "world unsound (more than before)" (fun case -> case.Unsound > 0) opened
    share "the party stands elsewhere at the end" (fun case -> case.Elsewhere) opened
    share "somebody or more is missing at the end" (fun case -> case.People > 0) opened
    share "a party member is missing" (fun case -> case.Party <> 0) opened
    share "a fight on, or not, wrongly" (fun case -> case.Fighting) opened

cases
|> List.choose (fun (_, _, outcome) ->
    match outcome with
    | Error why -> Some why
    | Ok _ -> None)
|> List.countBy id
|> List.iter (printfn "%A")

// The same lost pages: does the turn after each begin? The turn after the next page, and the one after the story's last.
let turns =
    [ for story in stories do
          for page in story.Pages do
              if page.Number > 0 then
                  stopped page.Number (lose page.Number story.Pages) ]

printfn
    "a later page lost, and the turn does not begin: %d of %d"
    (turns |> List.filter (List.isEmpty >> not) |> List.length)
    turns.Length

turns
|> List.concat
|> List.countBy id
|> List.sortByDescending snd
|> List.truncate 30
|> List.iter (fun (what, count) -> printfn "%5d %s" count what)
