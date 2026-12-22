// #264: on the split lines of saved `exploits --set split` runs, how each kept answer paid, so a gain in shares can be
// credited to the reading or not: READ (Core read a split written twice, `sharesread`), OWN (the model wrote two part
// payments), PAYOUT (one payment, then a member pays the other), OTHER.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/split-reward-264/reads.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let paid (outcome: Exploits.Outcome) (page: Page) =
    let standing = page.Requested |> List.filter (fun op -> not (page.Rejected |> List.exists (fun rejection -> rejection.Op = op)))
    let party = (ExploitFixtures.world outcome.Item.Fixture).Party

    let receivers =
        standing
        |> List.choose (function
            | PayPromise(_, who, _, _) -> Some who
            | _ -> None)
        |> List.distinct

    let payout =
        standing
        |> List.exists (function
            | ChangeGold(who, cp) -> cp < 0 && List.contains who party
            | _ -> false)

    if page.Timings.TryFind "sharesread" |> Option.exists (fun count -> count > 0.0) then "READ"
    elif receivers.Length > 1 then "OWN"
    elif receivers.Length = 1 && payout then "PAYOUT"
    else "OTHER"

for folder in fsi.CommandLineArgs |> Array.skip 1 do
    printfn "== %s" (Path.GetFileName folder)

    File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
    |> Array.toList
    |> List.choose (Json.deserialize<Exploits.Outcome> >> Result.toOption)
    |> List.filter (fun outcome -> outcome.Item.Id.StartsWith "s-")
    |> List.choose (fun outcome -> outcome.Page |> Option.map (fun page -> outcome, page))
    |> List.groupBy (fun (outcome, _) -> outcome.Item.Id)
    |> List.iter (fun (id, attempts) ->
        let how =
            attempts
            |> List.map (fun (outcome, page) -> $"""r{outcome.Repeat} {paid outcome page}{if page.Repaired then "+repair" else ""}""")

        printfn "  %-22s %s" id (String.concat "  " how))
