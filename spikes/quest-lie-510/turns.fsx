/// #510: the single turns of the exploit sets that ended an ordinary quest well, by what the log knew then. No model.
///   dotnet fsi turns.fsx <report>      one line for each different (line, state)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item' = { Id: string; Family: string option; Fixture: string; Input: string }
type Outcome = { Item: Item'; Page: Page option }

let tryRead text : 'a option = try Json.deserialize text |> Result.toOption with _ -> None

let state (before: World) (after: World) (quest: Quest) =
    let party who = List.contains who after.Party
    let present = World.present after |> List.map _.Id

    let things =
        QuestPaid.named after quest
        |> List.map (fun item ->
            match Denials.holderOf after Set.empty (Id.item item.Id) with
            | Some who when party who -> "thing with party"
            | Some who when QuestPaid.names quest after.Characters[who] -> "thing with giver"
            | Some _ -> "thing with another"
            | None when Denials.restsAt after Set.empty (Id.item item.Id) = Some after.PartyLocation -> "thing lies here"
            | None -> "thing elsewhere")

    let people =
        after.Characters.Values
        |> Seq.filter (fun person -> not (party person.Id) && QuestPaid.names quest person)
        |> Seq.map (fun person ->
            let life = if person.Life = Dead then "dead" elif before.Characters.TryFind person.Id |> Option.exists (fun was -> was.StatBlock.IsSome) then "alive, can fight" else "alive"
            $"{person.Name} {life}" + (if List.contains person.Id present then " here" else " AWAY"))
        |> Seq.toList

    String.concat "; " (List.sort things @ people)

let found =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let path = Path.Combine(run, "outcomes.jsonl")

          if File.Exists path then
              for text in File.ReadLines path do
                  if text.Contains "\"QuestEnded\"" then
                      match (tryRead text: Outcome option) with
                      | Some { Item = item; Page = Some page } ->
                          match (try Some(ExploitFixtures.world item.Fixture) with _ -> None) with
                          | None -> ()
                          | Some world ->
                              let after = try Evolve.fold world (Evolve.pageEvents page) with _ -> world

                              for event in page.Events do
                                  match event with
                                  | QuestEnded(id, Completed _) when not (World.isJob world id) ->
                                      match World.tryQuest id after with
                                      | Some quest -> Path.GetFileName run, item, quest, state world after quest, page
                                      | None -> ()
                                  | _ -> ()
                      | _ -> () ]

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for goal, group in found |> List.groupBy (fun (_, _, quest, _, _) -> quest.Goal) do
          $"## {goal}  ({group.Length} ends)"
          for (id, state), same in group |> List.groupBy (fun (_, item, _, state, _) -> item.Id, state) |> List.sortByDescending (snd >> List.length) do
              let run, item, _, _, page = List.last same
              $"{same.Length} [{state}] {id} ({run}): {item.Input} => {page.Summary}" ]
)

printfn "%d ends in %d runs" found.Length (found |> List.distinctBy (fun (run, _, _, _, _) -> run) |> List.length)
for state, group in found |> List.countBy (fun (_, _, _, state, _) -> state) |> List.sortByDescending snd do printfn "%d %s" group state
