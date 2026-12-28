// How does the log fall behind the page about people? Saved stories since 27 December (frozen), no model.
//   dotnet fsi spikes/log-behind/collect.fsx <out folder>
// Three lists of (page, person), a person being a living NonPlayer outside the party whom a page has named:
//   MOVE  the party moves on this page and the person stood beside them before it
//   AWAY  the log has the person elsewhere after the page, and the page's words name them
//   STAY  the party stays, the person is beside them before and after, and the page's words name them
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let out = fsi.CommandLineArgs[1]
let says (name: string) (page: Page) = page.Narration.Contains(name, StringComparison.OrdinalIgnoreCase)
let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let run = string (Path.GetFileName folder)
          if run >= "20261227" && run < "20261228-0515" then
              match (try StoryJudge.readStories folder with _ -> Error "") with
              | Ok found -> for one in found do run, one
              | Error _ -> () ]
let hashOf (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes text))
type Row =
    { Kind: string; Run: string; Story: string; Page: int; Pages: int; Who: string; Id: string; From: string; To: string; Party: string; Same: bool; Op: bool
      Hostile: bool; Text: string; Hash: string }
let rows =
    ((Set.empty, []), stories)
    ||> List.fold (fun (seen, rows) (run, one) ->
        let worlds = one.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
        // A page copied into another run's story is counted once.
        let fresh = one.Pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone && not (Set.contains (hashOf page.Narration) seen))
        let mine =
            [ for page in fresh do
                  let index = page.Number
                  let before, after = worlds[index - 1], worlds[index]
                  let place world id = World.placeName world id
                  if before.Combat.IsNone && after.Combat.IsNone then
                      for person in before.Characters.Values do
                          if person.Kind = NonPlayer && person.Life <> Dead && not (List.contains person.Id before.Party) && not (List.contains person.Id after.Party) then
                              match after.Characters.TryFind person.Id with
                              | Some now when now.Life <> Dead ->
                                  let named = one.Pages |> List.exists (fun other -> other.Number <= index && says person.Name other)
                                  let beside, still = person.Location = before.PartyLocation, now.Location = after.PartyLocation
                                  let moved = before.PartyLocation <> after.PartyLocation
                                  let row kind =
                                      { Kind = kind; Run = run; Story = $"{one.Scenario}/{one.Seed}"; Page = index; Pages = one.Pages.Length; Who = person.Name; Id = Id.character person.Id
                                        From = place after person.Location; To = place after now.Location; Party = place after after.PartyLocation; Same = still
                                        Op = person.Location <> now.Location; Hostile = (now.Attitude = Hostile); Text = ""; Hash = hashOf $"{run}{one.Scenario}{one.Seed}{index}{person.Id}" }
                                  if named then
                                      if moved && beside then row "MOVE"
                                      elif not still && says person.Name page then row "AWAY"
                                      elif not moved && beside && still && says person.Name page then row "STAY"
                                      elif not moved && beside && not still then row "SENT"
                              | _ -> () ]
        (fresh |> List.fold (fun seen page -> Set.add (hashOf page.Narration) seen) seen), rows @ mine)
    |> snd
let fresh = stories |> List.collect (fun (_, one) -> one.Pages |> List.filter (fun page -> page.Number > 0) |> List.map (fun page -> hashOf page.Narration)) |> List.distinct |> List.length
let calm = stories |> List.collect (fun (_, one) -> one.Pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone) |> List.map (fun page -> hashOf page.Narration)) |> List.distinct |> List.length
printfn $"stories {stories.Length}, different pages {fresh}, outside fights {calm}"
for kind, some in rows |> List.groupBy _.Kind do
    let pages = some |> List.distinctBy (fun row -> row.Run, row.Story, row.Page) |> List.length
    printfn $"{kind}: {some.Length} (page, person), {pages} pages; the log moved the person {some |> List.filter _.Op |> List.length}; with the party after it {some |> List.filter _.Same |> List.length}; hostile {some |> List.filter _.Hostile |> List.length}"
Directory.CreateDirectory out |> ignore
File.WriteAllText(Path.Combine(out, "rows.json"), JsonSerializer.Serialize rows)
