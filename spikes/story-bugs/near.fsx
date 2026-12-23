// #383, step 1: is somebody or something alive near the party who is not in the state? The question alone.
//   dotnet fsi spikes/story-bugs/near.fsx pick <runs folder>   (no model: 90 beats, unlabelled, to .run/near-beats.tsv)
//   dotnet fsi spikes/story-bugs/near.fsx ask <out.jsonl>      (Gemma, through gpu.sh: near-cases.tsv, each 3 times)
#load "saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let nearing =
    Regex(
        @"\b(footsteps?|thud\w*|thump\w*|scrap(e|es|ing)|growl\w*|breathing|clink\w*|clank\w*|skitter\w*|shape|shadows?|silhouette|something|someone|figure|voices?|eyes)\b",
        RegexOptions.IgnoreCase
    )

/// Everybody alive where the party is after the page, as the question lists them.
let here (turn: Saved.Turn) =
    World.present turn.After
    |> List.filter (fun person -> person.Life <> Dead)
    |> List.map (fun person -> $"{person.Name} ({person.Concept})")
    |> String.concat "; "

/// The pages play would ask about: a turn page that is no round and begins none, somebody in the party awake, and
/// nobody new made by the Resolver.
let asked (turn: Saved.Turn) =
    turn.Page.Round.IsNone
    && turn.After.Combat.IsNone
    && turn.After.Party |> List.exists (fun id -> turn.After.Characters.TryFind id |> Option.exists Sheet.canAct)
    && turn.After.Characters |> Map.forall (fun id _ -> turn.Before.Characters.ContainsKey id)

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

match fsi.CommandLineArgs[1] with
| "pick" ->
    let random = Random 383

    // One page a story: a third with a nearing word and nobody else here, a third with a word and others, a third any.
    let stories =
        Saved.stories fsi.CommandLineArgs[2]
        |> Seq.filter (fun (run, _) -> run >= "20261219")
        |> Seq.map Saved.turns
        |> Seq.map (List.filter asked)
        |> Seq.filter (List.isEmpty >> not)
        |> Seq.toList
        |> List.randomShuffleWith random

    let alone (turn: Saved.Turn) =
        World.present turn.After |> List.forall (fun person -> List.contains person.Id turn.After.Party || person.Life = Dead)

    let word (turn: Saved.Turn) = nearing.IsMatch turn.Page.Beat
    let kinds = [ (fun turn -> word turn && alone turn); (fun turn -> word turn && not (alone turn)); (fun _ -> true) ]

    let picked =
        stories
        |> List.indexed
        |> List.choose (fun (index, turns) ->
            match turns |> List.filter kinds[index % 3] with
            | [] -> None
            | fitting -> Some(index % 3, List.randomChoiceWith random fitting))
        |> List.groupBy fst
        |> List.collect (fun (_, group) -> group |> List.map snd |> List.truncate 30)
        |> List.randomShuffleWith random

    File.WriteAllLines(
        ".run/near-beats.tsv",
        picked
        |> List.mapi (fun index turn ->
            String.Join("\t", $"n%02d{index + 1}", $"{turn.Run}/{turn.Story}", turn.Page.Number, here turn, clean turn.Page.Beat))
    )

    printfn $"{picked.Length} beats of {stories.Length} stories"
| _ ->
    let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let engine = Shared.create http Llm.defaults
    let yesNo = [ "YES"; "NO" ]

    // near-cases.tsv: id, YES or NO (both readers), who is here, the beat.
    let cases =
        File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "near-cases.tsv"))
        |> Array.map (fun line -> let parts = line.Split '\t' in parts[0], parts[1], parts[2], parts[3])

    let answers =
        [ for _ in 1..3 do
              for id, label, here, beat in cases do
                  let odds =
                      (Shared.yesNoOdds engine "nearcheck" QuestionPrompts.nearRule (QuestionPrompts.nearQuestion here beat) CancellationToken.None)
                          .Result

                  let sure = Odds.allAtLeast 0.8 yesNo "YES" odds
                  File.AppendAllText(fsi.CommandLineArgs[2], Json.serialize {| Id = id; Label = label; Sure = sure; Odds = odds |} + "\n")
                  id, label, sure ]

    for label in yesNo do
        let verdicts =
            answers
            |> List.filter (fun (_, wanted, _) -> wanted = label)
            |> List.groupBy (fun (id, _, _) -> id)
            |> List.map (fun (id, group) -> id, 2 * (group |> List.filter (fun (_, _, sure) -> sure) |> List.length) > group.Length)

        let sure, other = verdicts |> List.partition snd
        let ids = List.map fst >> String.concat " "
        printfn $"labelled {label}: a sure YES on {sure.Length} of {verdicts.Length} (YES: {ids sure}; not: {ids other})"
