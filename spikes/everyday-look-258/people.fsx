// #258, offline: every person a saved story's arc made and a page named, whether or not that build wrote looks. What the
// writer would read at the first plot step after the naming page is rebuilt as play does (PlayersView.plain, lookAsk),
// with the run's own looks taken out. Loaded by the scripts that count, freeze and replay the people.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

type Person =
    { Run: string
      Story: string
      Page: int
      Name: string
      Before: Page list
      World: World
      Target: EntityRef
      Ask: PlayersView.LookAsk }

/// The page without the looks its step wrote.
let private withoutLooks (page: Page) =
    { page with
        Arced =
            page.Arced
            |> Option.map (List.filter (fun event -> not (event.IsLookWritten || event.IsLookRefused))) }

let private ofStory (run: string) (scenario: string, seed: int, pages: Page list) =
    let pages = pages |> List.map withoutLooks

    let step (found: Person list) index =
        let before = List.take (index + 1) pages
        let world = Evolve.ofPages before

        let fresh =
            if pages[index].Round.IsSome then
                []
            else
                PlayersView.plain before world
                |> List.filter (fun target ->
                    target.IsCharacter && not (found |> List.exists (fun person -> person.Target = target)))
                |> List.choose (fun target ->
                    PlayersView.lookAsk before world target
                    |> Option.map (fun ask ->
                        { Run = run
                          Story = $"{scenario} s{seed}"
                          Page = pages[index].Number
                          Name = ask.Name
                          Before = before
                          World = world
                          Target = target
                          Ask = ask }))

        found @ fresh

    [ 0 .. pages.Length - 1 ] |> List.fold step []

/// The people of one saved run, in story and page order; an error if this build cannot read it.
let ofRun (folder: string) : Result<Person list, string> =
    Images.readSet (Path.Combine(folder, "pages.jsonl"))
    |> Result.map (List.collect (ofStory (Path.GetFileName(folder.TrimEnd('/', '\\')))))
