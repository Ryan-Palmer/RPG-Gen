// #400: every turn on a round page in which someone rolled no attack, for one blind reader who says whether the page tells a
// blow by them (no model). Usage:
//   dotnet fsi spikes/round-pages-400/noblow.fsx <head run> <new run>[,<new run>] <out folder>
// Only the fights that both arms hold are taken. The files hold stories' text, so they stay out of the repo.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail

let storiesOf arm (runs: string) =
    runs.Split ','
    |> Array.toList
    |> List.collect (fun run ->
        match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
        | Ok set -> set |> List.map (fun (scenario, _, pages) -> arm, scenario, pages)
        | Error error -> failwithf "%A" error)

/// The round pages the run played itself, each with the world before and after it: the last fight's, from its first round.
let played (pages: Page list) =
    let rounds =
        pages
        |> List.scan (fun (_, world, _) page -> world, Evolve.fold world (Evolve.pageEvents page), Some page) (Evolve.empty, Evolve.empty, None)
        |> List.choose (fun (before, after, page) ->
            page |> Option.filter _.Round.IsSome |> Option.map (fun page -> before, page, after))

    let first = rounds |> List.tryFindIndexBack (fun (_, page, _) -> page.Round = Some 1) |> Option.defaultValue 0
    List.skip (min first rounds.Length) rounds

type Turn = { Who: CharacterId; Kind: string; Told: string }

/// The turns of a page in which nobody rolled an attack or cast to harm. Someone who was down already, or who fell or was
/// killed with no die of their own, had no turn. A foe that had given up has none either.
let turns (before: World, page: Page, after: World) =
    let combat = before.Combat |> Option.orElse after.Combat

    let own who =
        page.Rolls
        |> List.filter (function
            | Checked(actor, SavingThrow _, _, _, _) -> false
            | Checked(actor, _, _, _, _)
            | Contested(actor, _, _, _, _)
            | Refused(actor, _)
            | Skipped(actor, _)
            | Closed(actor, _, _)
            | Unrolled actor -> actor = who
            | _ -> false)

    let attacked who =
        page.Rolls
        |> List.exists (function
            | Attacked(actor, _, _, _, _, _, _, _) -> actor = who
            | _ -> false)

    let harmful who =
        page.Actions
        |> List.exists (fun act ->
            act.Actor = who
            && match act.Kind with
               | Breathe _ -> true
               | Cast(_, targets) -> targets |> List.exists (fun target -> not (List.contains target before.Party))
               | _ -> false)

    combat
    |> Option.map _.Order
    |> Option.defaultValue []
    |> List.map _.Id
    |> List.filter (fun who ->
        let stood = before.Characters.TryFind who |> Option.forall (fun one -> one.Life = Alive)
        let fell = after.Characters.TryFind who |> Option.exists (fun one -> one.Life <> Alive)
        let hostile = List.contains who before.Party || (before.Characters.TryFind who |> Option.forall (fun one -> one.Attitude = Hostile))
        stood && hostile && not (attacked who) && not (harmful who) && not (fell && (own who).IsEmpty))
    |> List.map (fun who ->
        let rolls = own who
        let orders = page.Actions |> List.filter (fun act -> act.Actor = who)

        let kind =
            if rolls |> List.exists (function Refused _ -> true | _ -> false) then "refused"
            elif rolls |> List.exists _.IsSkipped then "no foe left"
            elif rolls |> List.exists _.IsClosed then "moved in"
            elif rolls |> List.exists _.IsContested then
                if rolls |> List.exists (function Contested(_, _, _, _, true) -> true | _ -> false) then "contest won" else "contest lost"
            elif rolls |> List.exists _.IsChecked then
                if rolls |> List.exists (function Checked(_, _, _, _, true) -> true | _ -> false) then "check won" else "check lost"
            elif page.Events |> List.exists (function CombatantLeft(one, _) -> one = who | _ -> false) then "left"
            elif orders |> List.exists (fun act -> match act.Kind with Cast _ | UseFeature _ -> true | _ -> false) then "spell or feature"
            else "waited or guarded"

        let result =
            match kind with
            | "check won" | "contest won" -> "the dice: it WORKS"
            | "check lost" | "contest lost" -> "the dice: it FAILS"
            | "refused" -> "code refused it: it does not happen"
            | other -> other

        let words = orders |> List.map _.Intent |> String.concat " / "
        { Who = who; Kind = kind; Told = $"{after.Characters[who].Name}: {words} ({result})" })

match args with
| [ head; fresh; out ] ->
    Directory.CreateDirectory out |> ignore
    let heads, news = storiesOf "head" head, storiesOf "new" fresh
    let names stories = stories |> List.map (fun (_, scenario, _) -> scenario) |> Set.ofList
    let both = Set.intersect (names heads) (names news)
    let random = Random 400

    let pages =
        heads @ news
        |> List.filter (fun (_, scenario, _) -> both.Contains scenario)
        |> List.collect (fun (arm, scenario, pages) -> played pages |> List.map (fun one -> arm, scenario, one, turns one))
        |> List.filter (fun (_, _, _, found) -> not found.IsEmpty)
        |> List.sortBy (fun _ -> random.Next())

    let key =
        pages
        |> List.mapi (fun index (arm, scenario, (_, page, _), found) ->
            let number = $"p{index + 1:D3}"

            let text =
                [ $"=== {number}"
                  yield! found |> List.mapi (fun at turn -> $"TURN {number}.{at + 1} {turn.Told}")
                  "THE PAGE:"
                  page.Narration
                  "" ]
                |> String.concat "\n"

            text, found |> List.mapi (fun at turn -> $"{number}.{at + 1}\t{arm}\t{scenario}\t{page.Number}\t{Id.character turn.Who}\t{turn.Kind}"))

    File.WriteAllText(Path.Combine(out, "pages.txt"), key |> List.map fst |> String.concat "\n")
    File.WriteAllLines(Path.Combine(out, "..", Path.GetFileName out + "-key.tsv"), key |> List.collect snd)

    for (arm, kind), found in pages |> List.collect (fun (arm, _, _, found) -> found |> List.map (fun turn -> arm, turn.Kind)) |> List.groupBy id |> List.sort do
        printfn "%s\t%s\t%d" arm kind found.Length
| _ -> printfn "usage: noblow.fsx <head run> <new runs> <out folder>"
