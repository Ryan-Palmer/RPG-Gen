// #505, no model: a role cleaned out of a look when it is written (by the cast in the world at that moment), against the cleaning
// each reader does now (by the pages). Texts are counted once each.
//   dotnet fsi spikes/role-once-505/count.fsx <first run>
//   dotnet fsi spikes/role-once-505/count.fsx --own   (this PC's own stories: numbers only, never a text)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Text =
    { Who: string
      Role: string
      Written: string
      Made: bool
      ConceptHasRole: bool
      ByReader: bool
      AtWriting: bool }

let textsOf (turn: Saved.Turn) =
    let events = turn.Page.Events
    let seen = PlayersView.seenOn turn.Earlier events turn.Page.Narration turn.After

    [ for world, event in List.zip (List.scan Evolve.evolve turn.Before events |> List.truncate events.Length) events do
          let text (character: Character) written made =
              match StoryArc.castNamed world character.Name with
              | Some entry when StoryArc.repeats entry.Role written ->
                  [ { Who = character.Name
                      Role = entry.Role
                      Written = written
                      Made = made
                      ConceptHasRole = StoryArc.repeats entry.Role character.Concept
                      ByReader = PlayersView.withoutRole seen event <> Some event
                      AtWriting = StoryArc.withoutRole world character.Name written <> written } ]
              | _ -> []

          match event with
          | CharacterCreated character -> yield! text character character.Description true
          | DescriptionUpdated(EntityRef.Character id, written) ->
              match world.Characters.TryFind id with
              | Some character -> yield! text character written false
              | None -> ()
          | _ -> () ]

let report name (stories: int) (pages: int) (texts: Text list) =
    let texts = texts |> List.distinctBy (fun text -> text.Who, text.Written)
    let count test = texts |> List.filter test |> List.length
    printfn $"{name}: {stories} stories, {pages} pages, {texts.Length} different texts that say a role ({count _.Made} of somebody made, {count (_.Made >> not)} rewritten)"
    printfn $"  cleaned by both {count (fun text -> text.ByReader && text.AtWriting)}, only by the reader {count (fun text -> text.ByReader && not text.AtWriting)}, only at writing {count (fun text -> text.AtWriting && not text.ByReader)}, by neither {count (fun text -> not text.AtWriting && not text.ByReader)}"
    printfn $"  cleaned at writing, and the Concept does not hold the role: {count (fun text -> text.AtWriting && not text.ConceptHasRole)}"
    texts

match fsi.CommandLineArgs |> Array.toList with
| [ _; "--own" ] ->
    let root = "I:/Repos/RPGGen/stories"

    let found =
        [ for folder in Directory.GetDirectories root do
              match (try Store.load (Store.StoriesRoot root) (Path.GetFileName folder) with error -> Error error.Message) with
              | Ok story ->
                  let worlds =
                      story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  [ for index, page in List.indexed story.Pages do
                        { Saved.Run = ""
                          Saved.Story = ""
                          Saved.Page = page
                          Saved.Earlier = List.take index story.Pages
                          Saved.Before = worlds[index]
                          Saved.After = worlds[index + 1] } ]
              | Error _ -> () ]

    report "own" found.Length (List.sumBy List.length found) (found |> List.collect (List.collect textsOf)) |> ignore
| [ _; first ] ->
    let found =
        [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
              if String.CompareOrdinal(run, first) >= 0 then
                  Saved.turns (run, story) ]

    let texts = report "saved runs" found.Length (List.sumBy List.length found) (found |> List.collect (List.collect textsOf))

    for text in texts do
        if text.ByReader <> text.AtWriting || not text.ConceptHasRole then
            let kind = if not text.AtWriting then "reader only" elif not text.ByReader then "writing only" else "no role in Concept"
            printfn $"{kind}: [{text.Who}] {text.Written}\n    role: {text.Role}"
| _ -> failwith "usage: see the top of this file"
