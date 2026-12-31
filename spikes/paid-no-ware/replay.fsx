// The saved answers of sheet lines through this build's settle step and rules, no model (docs/design/paid-no-ware.md): who has what at the end.
// Usage: dotnet fsi spikes/paid-no-ware/replay.fsx <runs folder> <line,line> none|clear [part of a run's name]
// "none": no question gets an answer, so the answer stands as written. "clear": the sale question says SELL, and the bought question YES.
#load "../refs.fsx"

open System
open System.IO
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, lines, mode = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ',' |> Set.ofArray, fsi.CommandLineArgs[3]
let part = if fsi.CommandLineArgs.Length > 4 then fsi.CommandLineArgs[4] else ""

type Answers() =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let word =
                if mode <> "clear" then None
                elif body.Contains "Do the player's words buy" then Some "YES"
                elif body.Contains "SELL" then Some "SELL"
                else None

            match word with
            | None -> return new HttpResponseMessage(HttpStatusCode.NotFound, Content = new StringContent "no odds")
            | Some word ->
                let token = $"""{{"token":"{word}","logprob":0.0,"top_logprobs":[{{"token":"{word}","logprob":0.0}}]}}"""
                let reply = $"""{{"choices":[{{"index":0,"message":{{"role":"assistant","content":"{word}"}},"logprobs":{{"content":[{token}]}}}}]}}"""
                return new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(reply))
        }

let engine = Shared.create (new HttpClient(new Answers())) Llm.defaults

let judge (world: World) (start: Page) (page: Page) (short: CharacterId list) (ops: Op list) =
    let raw: Resolution =
        { Beat = page.Beat
          Time = Moments 6
          Ops = ops
          Reply = None
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    let settled, _, _, calls =
        (Settle.settle engine world [ start ] None false page.Actions page.Input raw CancellationToken.None).Result

    let mechanics: Mechanics.Outcome =
        { World = world
          Rolls = page.Rolls
          Events = []
          Attacked = Set.empty
          Rested = false
          Played = page.Actions |> List.map (fun action -> action, []) }

    let context: Decide.Context =
        { Decide.unchecked (Rng.seeded 7UL) with
            Denials =
                Some
                    { Denials.ofPage world mechanics.Played with
                        Said = page.Input
                        Short = short } }

    Resolve.attempt context world mechanics [ start ] page.Actions page.Input settled,
    calls |> List.map _.Agent |> List.filter (fun name -> name.Contains "asked" || name.Contains "owed" || name.Contains "paid") |> List.distinct

for folder in Directory.GetDirectories(runs, "202612*") |> Array.sort |> Array.filter _.Contains(part) do
    let path = Path.Combine(folder, "outcomes.jsonl")

    if File.Exists path then
        match (try Jsonl.read<MechanicsSheet.Outcome> path with error -> Error error.Message) with
        | Error _ -> ()
        | Ok found ->
            for outcome in found |> Seq.filter (fun one -> lines.Contains one.Id) do
                let start = (MechanicsScenes.scene outcome.Scene).Page
                let world = Evolve.ofPages [ start ]

                match outcome.Pages |> List.filter (fun page -> page.Number > 0) with
                | page :: _ ->
                    let first = page.FirstOps |> Option.map (fun ops -> judge world start page [] ops)
                    let short = first |> Option.map (fun (attempt, _) -> Gifts.short world attempt.Rejected) |> Option.defaultValue []

                    let show (name: string) (attempt: Resolve.Attempt, asked: string list) =
                        let after = attempt.World

                        let purses =
                            world.Characters.Values
                            |> Seq.choose (fun one ->
                                match after.Characters[one.Id].Purse - one.Purse with
                                | 0 -> None
                                | gold -> Some $"{Id.character one.Id} %+d{gold}")
                            |> List.ofSeq

                        let tills =
                            after.Shops |> Map.toList |> List.choose (fun (who, shop) ->
                                match shop.Till - world.Shops[who].Till with
                                | 0 -> None
                                | gold -> Some $"till %+d{gold}")

                        let where (item: Item) =
                            match item.Holder with
                            | HeldBy who -> Id.character who
                            | InLocation _ -> "GROUND"
                            | _ -> "inside"

                        let things =
                            after.Items.Values
                            |> Seq.filter (fun item -> world.Items.TryFind item.Id |> Option.forall (fun old -> old.Holder <> item.Holder))
                            |> Seq.map (fun item ->
                                let made = if world.Items.ContainsKey item.Id then "" else "made "
                                $"{made}{Id.item item.Id}>{where item}")
                            |> List.ofSeq

                        let words list = String.concat ", " list
                        printfn "  %s: %s | %s | asked %s | refused %d" name (words (purses @ tills)) (words things) (words asked) attempt.Rejected.Length

                    printfn "%s %s r%d" (Path.GetFileName(folder).Substring 9) outcome.Id outcome.Repeat
                    first |> Option.iter (show "first")
                    show "kept" (judge world start page short page.Requested)
                | [] -> ()
