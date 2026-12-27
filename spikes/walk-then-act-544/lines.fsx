// #544: the typed lines that hold a walk to a place already in the story and something else to do, for a reader. No model.
//   dotnet fsi spikes/walk-then-act-544/lines.fsx <out.jsonl>     one row a page; the heldout stories are left out
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let heldout =
    Directory.GetFiles("evals/scenarios/heldout", "*", SearchOption.AllDirectories)
    |> Array.map Path.GetFileNameWithoutExtension
    |> Set.ofArray

let walks =
    Regex(@"\b(go|goes|going|head|heads|walk|walks|return|returns|run|runs|follow|follows|enter|enters|leave|leaves|travel|travels|cross|crosses|climb|climbs|descend|descends|retreat|retreats|move|moves|step|steps|sneak|sneaks|creep|creeps|slip|slips|march|marches|hurry|hurries|rush|rushes|flee|flees|make for|makes for|come|comes|back to|into|down to|up to|set out|sets out|row|rows|sail|sails)\b", RegexOptions.IgnoreCase)

let joins = Regex(@"(,|;|\.\s+\w|\band\b|\bthen\b|\bwhile\b|\bto (find|ask|see|look|search|buy|talk|speak|warn|tell|get|help|attack|confront)\b)", RegexOptions.IgnoreCase)
let plain (name: string) = Regex.Replace(name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)
let names (input: string) (name: string) = Regex.IsMatch(input, $@"\b{Regex.Escape(plain name)}\b", RegexOptions.IgnoreCase)

let rows =
    [ for dir in Directory.GetDirectories runs |> Array.sort do
          if File.Exists $"{dir}/pages.jsonl" then
              for story in (try StoryJudge.readStories dir |> Result.defaultValue [] with _ -> []) do
                  if not (heldout.Contains story.Scenario) then
                      let mutable world = Evolve.empty

                      for page in story.Pages do
                          let before = world
                          world <- (try Evolve.pageEvents page |> Evolve.fold world with _ -> world)

                          if page.Number > 0 && page.Round.IsNone && before.Combat.IsNone && not (page.Input.StartsWith "/") then
                              let old = before.PartyLocation
                              let known = before.Locations.Values |> Seq.filter (fun place -> place.Id <> old) |> List.ofSeq
                              let after = world.PartyLocation
                              let said = known |> List.filter (fun place -> names page.Input place.Name)
                              let isMove = after <> old && before.Locations.ContainsKey after

                              if (isMove || not said.IsEmpty) && walks.IsMatch page.Input && joins.IsMatch page.Input then
                                  let there (place: LocationId) =
                                      before.Characters.Values
                                      |> Seq.filter (fun someone -> someone.Location = place && not (List.contains someone.Id before.Party))
                                      |> Seq.map _.Name
                                      |> String.concat ", "

                                  {| Run = Path.GetFileName dir
                                     Scenario = story.Scenario
                                     Seed = story.Seed
                                     Page = page.Number
                                     Input = page.Input
                                     From = before.Locations.TryFind old |> Option.map _.Name |> Option.defaultValue "?"
                                     Here = there old
                                     Said = said |> List.map _.Name
                                     To = (if isMove then Some before.Locations[after].Name elif after <> old then Some "(new place)" else None)
                                     There = (if isMove then there after else said |> List.map (fun place -> there place.Id) |> String.concat ", ")
                                     Actions = page.Actions |> List.map (fun action -> $"{Id.character action.Actor}: {action.Intent} [%A{action.Kind}]")
                                     Refused = page.Rolls |> List.choose (function Refused(_, reason) -> Some reason | _ -> None)
                                     Beat = page.Beat |} ]

File.WriteAllLines(fsi.CommandLineArgs[1], rows |> List.map Json.serialize)
printfn $"{rows.Length} pages, {(rows |> List.distinctBy _.Input).Length} distinct lines; moved to a known place {(rows |> List.filter _.To.IsSome).Length}"
