// #383: threats that are only heard. Word matching, so a rough count, for the design only.
// Usage: dotnet fsi spikes/story-bugs/unseen.fsx <runs folder>
#load "saved.fsx"

open System.Text.RegularExpressions
open RPGGen.Core

let near =
    Regex(
        @"\b(footsteps?|footfalls?|thud\w*|thump\w*|scrap(e|es|ing)|shuffl\w+|growl\w*|breathing|clink\w*|clank\w*|drag(s|ging)|skitter\w*|shape|shadows? (shift|move|stir)\w*|silhouette|something (heavy|large|unseen|moves|stirs))\b.*\b(closer|nearer|approach\w*|louder|toward|towards|just beyond|draws near|coming)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.Singleline
    )

/// Nobody but the party is here, alive, before or after the page.
let alone (turn: Saved.Turn) =
    [ turn.Before; turn.After ]
    |> List.forall (fun world ->
        World.present world
        |> List.forall (fun person -> List.contains person.Id world.Party || person.Life = Dead))

let unseen (turn: Saved.Turn) = turn.Page.Round.IsNone && alone turn && near.IsMatch turn.Page.Beat

let stories =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          let turns = Saved.turns story |> List.filter (fun turn -> turn.Run >= "20261219")
          if turns.Length >= 8 then turns ]

/// Lengths of the runs of pages, one after another, that hold it.
let runsOf (turns: Saved.Turn list) =
    ((0, []), turns)
    ||> List.fold (fun (length, ended) turn -> if unseen turn then length + 1, ended elif length > 0 then 0, length :: ended else 0, ended)
    |> fun (length, ended) -> if length > 0 then length :: ended else ended

let pages = List.concat stories
let hits = pages |> List.filter unseen
let runs = stories |> List.map runsOf
printfn $"stories {stories.Length}, pages {pages.Length}; pages with one {hits.Length}; stories with one {runs |> List.filter (List.isEmpty >> not) |> List.length}"
printfn $"runs {(List.concat runs).Length}; longer than 3 pages {List.concat runs |> List.filter (fun length -> length > 3) |> List.length}, in {runs |> List.filter (List.exists (fun length -> length > 3)) |> List.length} stories; longest {List.concat runs |> List.max}"

let nobody (turn: Saved.Turn) =
    turn.Page.Rolls |> List.exists (function Refused(_, why) -> Regex.IsMatch(why, "nobody here|is not here|no one here") | _ -> false)

printfn $"turn pages with an act refused because nobody is there: {pages |> List.filter nobody |> List.length}, with nobody else in the state {pages |> List.filter (fun turn -> nobody turn && alone turn) |> List.length}"

let next =
    [ for turns in stories do
          for one, two in List.pairwise turns do
              if unseen one then
                  not (alone two) && World.present two.After |> List.exists (fun person -> not (Map.containsKey person.Id two.Before.Characters)) ]

printfn $"on the page after one, somebody new is in the state: {next |> List.filter id |> List.length} of {next.Length}"
for turn in hits |> List.randomSampleWith (System.Random 383) 14 do printfn $"\n{turn.Story} p{turn.Page.Number} IN {turn.Page.Input}\n  {turn.Page.Beat}"
