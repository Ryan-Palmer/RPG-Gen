// #517, second look: every fresh round page since 24 December, of every run, with a refused act of a hero who could act; who
// refused it (the rules, or the orders call's own Impossible), whether the turn did anything else, what the storyteller is
// given for it today (`Prompts.roundDice`), and the beat. No model.
//   dotnet fsi spikes/refused-told-517/rounds.fsx <runs folder> <first run> <out.json>     (out.json holds story text)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()
let turns = [ for story in Saved.stories runs do yield! Saved.turns story ] |> List.filter _.Page.Round.IsSome
let firstIn = turns |> List.groupBy _.Page.Narration |> List.map (fun (text, same) -> text, (same |> List.map _.Run |> List.min)) |> Map.ofList

let fresh =
    turns
    |> List.filter (fun turn -> String.CompareOrdinal(turn.Run, first) >= 0 && firstIn[turn.Page.Narration] = turn.Run)
    |> List.distinctBy _.Page.Narration

let who = function
    | Checked(id, _, _, _, _) | Contested(id, _, _, _, _) | Attacked(id, _, _, _, _, _, _, _) | Unrolled id
    | Refused(id, _) | Skipped(id, _) | Closed(id, _, _) | Helped(id, _, _) | DeathSave(id, _, _) -> Some id
    | Initiative _ -> None

let rows =
    [ for turn in fresh do
          let page = turn.Page
          for id in turn.Before.Party do
              let rolls = page.Rolls |> List.filter (fun roll -> who roll = Some id)
              let refused = rolls |> List.choose (function Refused(_, why) when not (why.Contains "cannot act right now") -> Some why | _ -> None) |> List.distinct
              if not refused.IsEmpty && Sheet.canAct turn.Before.Characters[id] then
                  let orders = page.Actions |> List.filter (fun action -> action.Actor = id)
                  let told: RoundTurns.Told = { Id = TurnId(Id.character id); Who = id; Rolls = rolls; Orders = orders; Said = None }
                  let round: RoundTurns.Round = { Initiative = []; Turns = [ told ]; End = []; Leaving = None }
                  let answered = page.Interpreted |> Option.map (_.Answer >> List.filter (fun action -> action.Actor = id)) |> Option.defaultValue []
                  for why in refused do
                      let act = orders |> List.tryFind (fun order -> order.Kind = Impossible why) |> Option.orElse (List.tryLast orders)
                      {| Run = turn.Run; Story = turn.Story; Page = page.Number; Hero = Slice.name turn.Before id
                         Why = clean why
                         // Lines of code's own for a try came on 25 December, 12:37.
                         IsAfter400 = String.CompareOrdinal(turn.Run, "20261225-13") >= 0
                         ByModel = answered |> List.exists (fun one -> one.Kind = Impossible why)
                         Alone = rolls |> List.forall _.IsRefused
                         Act = act |> Option.map (_.Intent >> clean) |> Option.defaultValue ""
                         Given = Prompts.roundDice turn.After round |> String.concat " // "
                         Input = clean page.Input; Beat = clean page.Beat
                         Before = turn.Earlier |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
                         Narration = page.Narration |} ]

for name, pages, found in
    [ "before #400's lines", fresh |> List.filter (fun turn -> String.CompareOrdinal(turn.Run, "20261225-13") < 0), rows |> List.filter (_.IsAfter400 >> not)
      "after", fresh |> List.filter (fun turn -> String.CompareOrdinal(turn.Run, "20261225-13") >= 0), rows |> List.filter _.IsAfter400 ] do
    printfn $"{name}: {pages.Length} fresh round pages; {found.Length} refused acts on {(found |> List.distinctBy _.Narration).Length}; alone in the turn {(found |> List.filter _.Alone).Length}; refused by the orders call itself {(found |> List.filter _.ByModel).Length}; the storyteller's dice lines hold the refusal for {(found |> List.filter (fun row -> row.Given.Contains(row.Why.TrimEnd('.')))).Length}"

File.WriteAllText(out, Json.serialize rows)
