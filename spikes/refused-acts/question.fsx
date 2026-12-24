// History: runs only on the build of 852cc9de. Mark 6 failed (11 of 20 false claims found, 12 needed) and the claims part came out.
// #392: the claim question alone, in both orders. Gemma, through gpu.sh.
//   dotnet fsi spikes/refused-acts/question.fsx tune <runs folder>   tune-claims.tsv: lines of saved stories, labelled by hand
//   dotnet fsi spikes/refused-acts/question.fsx blind                blind-lines.jsonl: mark 6, read once
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item = { Id: int; Hero: string; Carried: string list; Story: string list; Line: string; Thing: string; Truth: string; Why: string }

let items =
    match fsi.CommandLineArgs[1] with
    | "blind" -> File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "blind-lines.jsonl")) |> Array.filter (String.IsNullOrWhiteSpace >> not) |> Array.map (Json.deserialize<Item> >> Result.defaultWith (fun error -> failwith $"{error}")) |> List.ofArray
    | _ ->
        File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "tune-claims.tsv"))
        |> List.ofArray
        |> List.mapi (fun index line ->
            match line.Split '\t' with
            | [| truth; run; name; number; who; thing |] ->
                let turn =
                    StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[2], run))
                    |> Result.defaultWith failwith
                    |> List.collect (fun story -> Saved.turns (run, story))
                    |> List.find (fun turn -> turn.Story = name && turn.Page.Number = int number)
                let hero = turn.Before.Characters[CharacterId who]
                { Id = index; Hero = hero.Name; Carried = World.itemsHeldBy hero.Id turn.Before |> List.map _.Name; Story = Claims.told turn.Earlier hero thing; Line = turn.Page.Input; Thing = thing; Truth = truth; Why = "" }
            | _ -> failwith line)

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

// The copier first: a thing it does not copy is never asked about, so a false claim it misses is told as true.
if fsi.CommandLineArgs[1] = "copy" then
    for index, line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "tune-claims.tsv")) |> List.ofArray |> List.indexed do
        match line.Split '\t' with
        | [| truth; run; name; number; who; thing |] ->
            let turn =
                StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[2], run))
                |> Result.defaultWith failwith
                |> List.collect (fun story -> Saved.turns (run, story))
                |> List.find (fun turn -> turn.Story = name && turn.Page.Number = int number)
            let acts = turn.Page.Actions |> List.filter (fun action -> List.contains action.Actor turn.Before.Party)
            let ids = Schema.Ids.ofSeen (PlayersView.seen turn.Earlier "" turn.Before)
            let copied, _ =
                (Shared.tryJson<Shared.ClaimedThings> engine.ClaimCopier "ClaimedThings" (Schema.forType<Shared.ClaimedThings> ids) (OutcomePrompts.claimUser turn.Before turn.Page.Input acts) CancellationToken.None).Result
            let shown =
                match copied with
                | Ok reply -> reply.Things |> List.map (fun claim -> Id.character claim.Actor + ": " + claim.Words + (if claim.Sort.IsThing then "" else " (no thing)")) |> String.concat "; "
                | Error error -> error
            // Then the whole step as play takes it, with every act played.
            let quiet = acts |> List.map (fun action -> { action with Kind = NoRoll "ordinary" })
            let mechanics = Mechanics.run (Rng.fixedRolls [ 10 ]) turn.Before quiet
            let untrue, calls = (SideQuestions.falseClaims engine turn.Before ids turn.Earlier turn.Page.Input mechanics CancellationToken.None).Result
            let told = untrue |> List.map (fun claim -> $"{Id.character claim.Actor}: {claim.Words}") |> String.concat "; "
            printfn $"   TOLD AS FALSE: [{told}]  calls {calls.Length}"
            printfn $"{truth, -5} {index, 2} {who} [{thing}] <- {shown}  ({turn.Page.Input})"
        | _ -> failwith line
    exit 0

let answered =
    [ for item in items do
          let ask = OutcomePrompts.claimQuestion item.Hero item.Carried item.Story item.Line (Objects.bare item.Thing)
          let odds = [ for order in OutcomePrompts.claimOrders -> (Shared.askOdds engine "claimcheck" OutcomePrompts.claimRule (ask order) Claims.answers CancellationToken.None).Result |> fst ]
          let shown = odds |> List.map (function Some found -> found |> Map.toList |> List.map (fun (word, share) -> $"{word} {share:F2}") |> String.concat " " | None -> "none") |> String.concat " | "
          let said = Claims.isFalse odds
          printfn $"""{(if said = (item.Truth = "FALSE") then "  " else "X ")}{item.Truth, -5} {item.Id, 3} {item.Hero} [{item.Thing}] {shown}  {item.Why}"""
          item, said ]

let count truth said = answered |> List.filter (fun (item, answer) -> item.Truth = truth && answer = said) |> List.length
printfn $"""false found {count "FALSE" true} of {count "FALSE" true + count "FALSE" false}; true called false {count "TRUE" true} of {count "TRUE" true + count "TRUE" false}"""
