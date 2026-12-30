/// #599: what one page that is lost out of the middle does to the rest of its story. Reads saved stories, writes nothing.
/// dotnet fsi -I <folder with the built Server DLLs> spikes/damaged-599/lost.fsx <folder of stories or of runs> [most stories]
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

type Outcome =
    { Unsound: int
      Elsewhere: bool
      People: int
      Party: int
      Fighting: bool }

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
