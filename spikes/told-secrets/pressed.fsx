// #444: the other side. A hero wins a roll to get an answer out of somebody whose role hides something: is there a truth in the notebook about them,
// and does the page come near what they hide? No model.   dotnet fsi spikes/told-secrets/pressed.fsx <runs folder> <first day> <out.md>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let telling =
    Regex(@"\b(secret|debts?|stolen|disgraced|traitor|spy|impostor|smuggl\w*|thie\w*|corrupt|illicit|illegal|lookout|bribes?|contraband|criminal|hides? (?:that|how|the|a|an|his|her|their))\b", RegexOptions.IgnoreCase)

let social = function
    | SkillCheck(Persuasion | Deception | Intimidation | Insight) -> true
    | _ -> false

let stems (text: string) =
    Pacing.words (text.Replace("-", " "))
    |> Array.filter (fun word -> word.Length > 2 && not (Pacing.stopWords.Contains word))
    |> Array.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofArray

let turns =
    [ for run, story in Saved.stories runs do
          if run.CompareTo since >= 0 then
              yield! Saved.turns (run, story) |> List.filter _.Page.Round.IsNone ]
    // Runs replay copies of a story: a page counts once.
    |> List.distinctBy (fun turn -> turn.Page.Narration)

let people =
    [ for turn in turns do
          for person in World.present turn.Before do
              if person.Kind = NonPlayer && not (List.contains person.Id turn.Before.Party) && telling.IsMatch person.Concept then
                  let truths = turn.Before.Notebook.Secrets |> List.filter (fun secret -> PlayersView.named person.Name secret.Truth)
                  turn, person, truths ]

let pressed =
    people
    |> List.filter (fun (turn, person, _) ->
        turn.Page.Rolls
        |> List.exists (function
            | Checked(actor, check, _, _, true) when social check ->
                turn.Page.Actions
                |> List.exists (fun action ->
                    match action.Kind with
                    | Check(_, check, _, _, Some(ObstacleId target)) -> action.Actor = actor && social check && CharacterId target = person.Id
                    | _ -> false)
            | Contested(actor, _, _, _, true) ->
                turn.Page.Actions
                |> List.exists (fun action ->
                    match action.Kind with
                    | Contest(check, opponent, _) -> action.Actor = actor && social check && opponent = person.Id
                    | _ -> false)
            | _ -> false))

let each (rows: (Saved.Turn * Character * Secret list) list) = rows |> List.distinctBy (fun (_, person, _) -> person.Name, person.Concept)
let named rows = rows |> List.filter (fun (_, _, truths: Secret list) -> not truths.IsEmpty) |> List.length
printfn $"{turns.Length} turn pages; people who hide: {(each people).Length}, with a truth that names them at any time: {people |> List.filter (fun (_, _, truths) -> not truths.IsEmpty) |> each |> List.length}"
printfn $"pressed and won: {pressed.Length} pages, {(each pressed).Length} people; with a truth that names them: {named pressed}, earned: {pressed |> List.filter (fun (_, _, truths) -> truths |> List.exists Notebook.earned) |> List.length}"

File.WriteAllLines(
    out,
    [ for index, (turn, person, truths) in List.indexed pressed do
          let near = Set.intersect (stems person.Concept - stems person.Name) (stems turn.Page.Narration) |> Set.count
          $"# w{index + 1}  ({turn.Run} {turn.Story} p{turn.Page.Number}; shares {near})"
          $"{person.Name}: {person.Concept}"
          for truth in truths do $"TRUTH ({truth.EarnedOn}): {truth.Truth}"
          $"PLAYER: {turn.Page.Input}"
          $"PAGE: {turn.Page.Narration.ReplaceLineEndings(string ' ')}"
          "" ]
)
