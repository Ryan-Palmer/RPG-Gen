// #582: every saved act by which a hero ties somebody up: what the Interpreter made of it, and whether it still rolls. No model.
//   dotnet fsi spikes/bound-582/ties.fsx <out.md>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

/// Wider than the rule's own words, to show what it misses.
let tying =
    Regex(
        @"\b(tie[sd]?|tying|bind(s|ing)?|bound|rop(e|es|ing)|truss\w*|lash(es|ing)?|shackl\w*|manacl\w*|cuff\w*|handcuff\w*|hogtie\w*|secur(e|es|ing)|restrain(s|ing)?|knots?)\b",
        RegexOptions.IgnoreCase
    )

let isSheet (run: string) = run.Contains("sheet", StringComparison.OrdinalIgnoreCase)

let rows =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fst >> isSheet >> not)
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.collect (fun turn ->
        let world = turn.Before
        let isHelpless (person: Character) = Asked.isBeaten world person.Id || person.Conditions.ContainsKey Unconscious

        [ for action in turn.Page.Actions do
              if List.contains action.Actor world.Party && tying.IsMatch action.Intent then
                  let target =
                      match action.Kind with
                      | Contest(_, opponent, _) -> world.Characters.TryFind opponent
                      | Check(_, _, _, _, Some against) -> world.Characters.TryFind(CharacterId(Id.obstacle against))
                      | _ -> None

                  let near =
                      world.Characters.Values
                      |> Seq.filter (fun person ->
                          person.Location = world.PartyLocation && person.Life <> Dead && not (List.contains person.Id world.Party) && isHelpless person)
                      |> Seq.toList

                  if target.IsSome || not near.IsEmpty then
                      {| Run = turn.Run
                         Page = turn.Page.Number
                         Intent = action.Intent
                         Kind = $"%A{action.Kind}".Replace("\n", " ")
                         IsRolled = action.Kind.IsContest || action.Kind.IsCheck
                         IsHelpless = match target with Some person -> isHelpless person | None -> not near.IsEmpty
                         Attitude = target |> Option.map _.Attitude
                         Fled = (target |> Option.toList) @ near |> List.exists _.Tags.Contains("fled")
                         IsMended = Prisoners.isTying world action |} ])
    |> Seq.toList

let lines =
    [ for row in rows |> List.sortBy (fun row -> row.IsHelpless, row.IsMended) do
          $"- helpless {row.IsHelpless}, rolled {row.IsRolled}, no roll now {row.IsMended}, fled {row.Fled}, {row.Attitude}: {row.Intent} | {row.Kind} ({row.Run} p{row.Page})" ]

File.WriteAllLines(fsi.CommandLineArgs[1], lines)
let count name test = printfn $"{name}: {rows |> List.filter test |> List.length}"
count "tying words near somebody" (fun _ -> true)
count "rolled, helpless" (fun row -> row.IsRolled && row.IsHelpless)
count "of these no roll now" (fun row -> row.IsRolled && row.IsHelpless && row.IsMended)
count "no roll now, tagged fled" (fun row -> row.IsMended && row.Fled)
