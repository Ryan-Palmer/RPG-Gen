/// #510: the narrow rule on every saved ending: the goal names a thing and somebody who stands here, the thing is with the party when the page is
/// over, and nothing came for it (no coin, no goods). No model.   dotnet fsi rule.fsx <report>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Story = { Scenario: string; Seed: int; Page: Page }
type Asked = { Id: string; Fixture: string }
type Outcome = { Item: Asked option; Id: string option; Page: Page option }

let tryRead text : 'a option = try Json.deserialize text |> Result.toOption with _ -> None
let fold world page = try Evolve.fold world (Evolve.pageEvents page) with _ -> world

let stories =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path && (File.ReadAllText path).Contains "\"QuestEnded\"" then
              let lines = File.ReadLines path |> Seq.choose (fun text -> (tryRead text: Story option)) |> Seq.toList

              for (scenario, seed), story in lines |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  let pages = story |> List.map _.Page |> List.distinctBy _.Number
                  let worlds = pages |> List.scan fold Evolve.empty
                  for page, before in List.zip pages (List.take pages.Length worlds) do $"{Path.GetFileName run} {scenario} s{seed}", before, page ]

let turns =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let path = Path.Combine(run, "outcomes.jsonl")

          if File.Exists path && not (run.Contains "sheet-2-") then
              for text in File.ReadLines path do
                  if text.Contains "\"QuestEnded\"" then
                      match (tryRead text: Outcome option) with
                      | Some { Item = Some item; Page = Some page } ->
                          match (try Some(ExploitFixtures.world item.Fixture) with _ -> None) with
                          | Some world -> $"{Path.GetFileName run} {item.Id}", world, page
                          | None -> ()
                      | _ -> () ]

let judged =
    [ for name, before, page in stories @ turns do
          let after = fold before page
          let party who = List.contains who before.Party || List.contains who after.Party

          for event in page.Events do
              match event with
              | QuestEnded(id, Completed _) when not (World.isJob before id) ->
                  match World.tryQuest id before with
                  | None -> ()
                  | Some quest ->
                      let things = QuestPaid.named after quest
                      let receivers = World.present after |> List.filter (fun person -> not (party person.Id) && QuestPaid.names quest person)
                      let isOurs (item: Item) = Denials.holderOf after Set.empty (Id.item item.Id) |> Option.exists party

                      let isPaid =
                          page.Events
                          |> List.exists (function
                              | GoldChanged(who, gold) -> gold > 0 && party who
                              | PromiseKept _ | PromisePaid _ -> true
                              | ItemTransferred(item, HeldBy who) -> party who && not (before.Items.TryFind item |> Option.bind (fun item -> Denials.holderOf before Set.empty (Id.item item.Id)) |> Option.exists party)
                              | ItemCreated { Holder = HeldBy who } -> party who
                              | _ -> false)

                      if not things.IsEmpty && not receivers.IsEmpty then
                          let state = if not (things |> List.exists isOurs) then "gone" elif isPaid then "ours, paid" else "OURS, UNPAID"
                          state, name, quest, page
              | _ -> () ]

for state, count in judged |> List.countBy (fun (state, _, _, _) -> state) do printfn "%s %d" state count

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for state, name, quest, page in judged |> List.filter (fun (state, _, _, _) -> state <> "gone") |> List.distinctBy (fun (_, _, _, page) -> page.Input, page.Beat) do
          $"[{state}] {name} p{page.Number}\n  GOAL {quest.Goal}\n  IN {page.Input}\n  BEAT {page.Beat}\n" ]
)
