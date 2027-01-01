/// Saved pages where the player's words go to a known place and the log stays (A), and where the answer moves the party to a place
/// that the words do not name (B). No model. `rule` is what the build in the Eval's bin does with the page.
///   dotnet fsi spikes/page-and-log/cases.fsx <runs folder> <out.tsv: holds the lines, keep it in .run>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let clean (text: string) = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')

let rowOf (turn: Saved.Turn) =
    let world, page = turn.Before, turn.Page
    let named (place: LocationId) (text: string) =
        text.Contains(StoryArc.bareName (World.placeName turn.After place), StringComparison.OrdinalIgnoreCase)
    let moved = page.Events |> List.exists _.IsPartyMoved
    let goal = PartyMove.goalOf turn.Earlier world page.Input
    let row kind (place: LocationId) =
        let rolls =
            page.Rolls |> List.choose (function
                | Checked(_, check, _, _, isWon) -> Some(sprintf "%A %s" check (if isWon then "won" else "lost") |> clean)
                | _ -> None) |> String.concat "; "
        let after = Evolve.fold world (page.Events |> List.filter (fun event -> not event.IsPartyMoved && not event.IsCharacterMoved))
        let rule =
            if (PartyMove.walkFor turn.Earlier world page.Input |> Option.orElse (PartyMove.endsAt turn.Earlier world page.Input)).IsSome then "begins"
            else
                match kind with
                | "A" -> sprintf "%A" (PageAndLog.going turn.Earlier after page.Input page.Rolls page.Beat page.Requested) |> clean
                | _ -> sprintf "%A" (PageAndLog.untold turn.Earlier world page.Input page.Beat page.Requested) |> clean
        Some [ kind; turn.Run; turn.Story; string page.Number; Id.location world.PartyLocation; Id.location place
               (if (Road.enemiesAt world world.PartyLocation).IsEmpty then "-" else "foe"); rolls; clean page.Input; clean page.Beat; rule ]
    match goal with
    | Some place when not moved && not turn.After.Combat.IsSome -> row "A" place
    | None when moved ->
        page.Requested
        |> List.tryPick (function MoveParty place when place <> world.PartyLocation && turn.After.PartyLocation = place -> Some place | _ -> None)
        |> Option.filter (fun place -> not (named place page.Input))
        |> Option.bind (row "B")
    | _ -> None

let rows =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> [ "heldout"; "n0"; "going-blind"; "sheet-2" ] |> List.forall (run.Contains >> not))
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (String.IsNullOrWhiteSpace turn.Page.Input))
    |> Seq.choose (fun turn -> try rowOf turn with error -> None)
    |> Seq.distinctBy (fun row -> row[8], row[9])
    |> Seq.map (String.concat "\t")
    |> Array.ofSeq
File.WriteAllLines(out, rows)
printfn "%d A, %d B" (rows |> Array.filter (fun row -> row.StartsWith "A") |> Array.length) (rows |> Array.filter (fun row -> row.StartsWith "B") |> Array.length)
