// Refusals of an act for a thing the hero is said not to have, and for a blow at nobody, over the saved story runs. No model.
//   dotnet fsi spikes/wrong-refusals/count.fsx <runs folder> <first day, e.g. 20261220> <out.tsv>
// "still": this build's object check, asked again with the same words, refuses too. The Interpreter's own refusals have no
// check to ask again. out.tsv holds story text: never commit it.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type Row =
    { Run: string; Story: string; Number: int; Input: string; Actor: string; Intent: string; Reason: string
      By: string; Thing: string; Still: bool; InIntent: bool; Told: bool; Carries: string }

let turnPages =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 then
              yield! Saved.turns story |> List.filter _.Page.Round.IsNone ]

let (|HasNo|_|) (reason: string) =
    let found = Regex.Match(reason, @"^\S+(?: \S+)? has no (.+)$")
    if found.Success then Some found.Groups[1].Value else None

let rows =
    [ for turn in turnPages do
          for action in turn.Page.Actions do
              match action.Kind, turn.Before.Characters.TryFind action.Actor with
              | Impossible reason, Some actor when List.contains actor.Id turn.Before.Party ->
                  let thing = match reason with HasNo thing -> thing | _ -> ""
                  let nobody = reason.StartsWith "no attack is made: nobody here is its target"
                  if nobody || thing <> "" then
                      let checkRefused = turn.Page.Timings.TryFind "objectrefused" |> Option.exists (fun count -> count > 0.0)
                      let words = Objects.words thing
                      let intent = Objects.words action.Intent
                      let earlier = turn.Earlier |> List.rev |> List.truncate 3 |> List.map _.Narration |> String.concat " " |> Objects.words
                      { Run = turn.Run; Story = turn.Story; Number = turn.Page.Number; Input = turn.Page.Input
                        Actor = actor.Name; Intent = action.Intent; Reason = (if nobody then "nobody here" else reason)
                        By = (if nobody then "target question" elif checkRefused then "object check" else "interpreter or older")
                        Thing = thing
                        Still = (thing <> "" && (Objects.check turn.Before actor turn.Page.Input (Some thing)).IsSome)
                        InIntent = not (Set.intersect words intent).IsEmpty
                        Told = not (Set.intersect words earlier).IsEmpty
                        Carries = World.itemsHeldBy actor.Id turn.Before |> List.map _.Name |> String.concat ", " }
              | _ -> () ]

printfn $"{turnPages.Length} turn pages of play since {first}; {rows.Length} such refusals"
let distinct = rows |> List.distinctBy (fun row -> row.Input, row.Actor, row.Reason)
printfn $"{distinct.Length} different (line, hero, reason)"

for by, group in distinct |> List.groupBy _.By do
    let count choose = group |> List.filter choose |> List.length
    printfn $"{by}: {group.Length} different, {(rows |> List.filter (fun row -> row.By = by)).Length} pages; this build's check still refuses {count _.Still}; the thing is not in the act itself {count (fun row -> not row.InIntent)}; one of the last 3 pages names it {count _.Told}"

for thing, group in distinct |> List.filter _.Still |> List.groupBy (fun row -> row.Thing.ToLowerInvariant()) |> List.sortByDescending (snd >> List.length) |> List.truncate 60 do
    printf $"{thing} {group.Length}; "

File.WriteAllLines(out, distinct |> List.map (fun row ->
    String.Join("\t", row.By, row.Still, row.InIntent, row.Told, row.Actor, row.Reason, row.Intent, row.Input.ReplaceLineEndings " ", row.Carries, row.Run, row.Story, row.Number)))
