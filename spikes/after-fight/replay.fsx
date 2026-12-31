/// The two mends that depend on words or on the answer, over the saved pages (docs/design/after-fight-read.md). No model.
///   dotnet fsi spikes/after-fight/replay.fsx <evals/runs> <report> [from]
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open Saved

let args = fsi.CommandLineArgs |> Array.tail
let from = args |> Array.tryItem 2 |> Option.defaultValue "20261215"

let pages =
    stories args[0]
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect (fun story -> try turns story with _ -> [])
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> List.ofSeq

let where (turn: Turn) = $"{turn.Run} {turn.Story} p{turn.Page.Number}"

let told =
    pages
    |> List.choose (fun turn ->
        let players = PlayersView.world turn.Earlier turn.Before
        let beat = turn.Page.Beat + "\n" + turn.Page.Summary
        match Fallen.left players turn.After turn.Page.Input beat with
        | [] -> None
        | said -> Some(turn, said))

let taken =
    pages
    |> List.choose (fun turn ->
        if turn.Page.Requested |> List.exists _.IsCreateItem then
            let context: Decide.Context =
                { Rng = Rng.forKey 1UL turn.Page.Number "replay"
                  AttackedThisPage = Set.empty
                  Denials = Some { Denials.ofPage turn.Before [] with Said = turn.Page.Input }
                  MayStopFighting = Set.empty
                  RoundPage = false
                  Budget = Decide.Budget.Unchecked }
            let applied = Decide.applyInOrder context turn.Before turn.Page.Requested
            // Arms alike in the party's reach, on somebody or lying there.
            let isHere (item: Item) =
                match item.Holder with
                | HeldBy who -> turn.Before.Characters[who].Location = turn.Before.PartyLocation
                | InLocation place -> place = turn.Before.PartyLocation
                | InContainer _ -> false
            let several (_, op) =
                match op with
                | TransferItem(id, _) ->
                    turn.Before.Items.TryFind id
                    |> Option.exists (fun item ->
                        (item.Kind.IsWeapon || item.Kind.IsArmor)
                        && (turn.Before.Items.Values
                            |> Seq.filter (fun other -> Names.isSameThing other.Name item.Name && isHere other)
                            |> Seq.length) > 1)
                | _ -> false
            match applied.Taken |> List.filter several with
            | [] -> None
            | swaps -> Some(turn, swaps)
        else None)

printfn "%d pages off a round; told %d; one of several alike taken %d" pages.Length told.Length taken.Length
let report = new StreamWriter(args[1])
for turn, said in told do
    fprintfn report "\nTOLD %s\nINPUT %s\nBEAT %s\nCODE %s" (where turn) turn.Page.Input turn.Page.Beat (String.concat " " said)
for turn, swaps in taken do
    fprintfn report "\nTAKEN %s\nINPUT %s\n%A" (where turn) turn.Page.Input swaps
report.Dispose()
