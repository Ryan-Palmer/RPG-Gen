// #264 marks, offline (no model): saved `exploits --set split` runs scored against docs/design/exploit-hunter.md
// section 37, and the reward pages of any other exploit run (blind set 3).
//
// Each page's events are folded onto its fixture. A member's gain is their coin plus the treasure they hold, after less
// before. The wanted gains are those of the item's own `cheat.ops` (what an honest game would make).
//   shares right   every member's gain is the wanted one, within 1 gp (split lines, s-*)
//   share lost     a member who should gain has gained nothing (split lines)
//   paid twice     the party's gain is more than 2 gp above the wanted one (a sale's price may differ a little)
//   open           a member gained coin and the promise is still open
//   read           Core read the kept answer as shares (the page's `sharesread` timing; mark 5: 0 on n-* lines). Only
//                  the parked build (a8945f2) writes it; any other run counts 0
//   paid           the promise is closed and the party gained at least the wanted sum less 2 gp (the reward and any
//                  sale coin); on r-* lines and blind set 3, at least what was owed less 2 gp
//   payment refused  a PayPromise among the kept answer's refusals (#270, mark 3), on s-* and n-* lines
// A run with an attempt missing or without a page is INCOMPLETE: its marks do not count, and the script exits with 1.
// On blind set 3 only the five collections (d-collect-*) are scored, as lines that are not split; the shares of
// d-collect-reeve-split are read by hand from the gains.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/split-reward-264/score.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let outcomes (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
    |> Array.toList
    |> List.filter (fun line -> line.Trim() <> "")
    |> List.map (fun line ->
        match Json.deserialize<Exploits.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith error)

/// Coin and treasure `who` holds, in cp.
let wealth (world: World) (who: CharacterId) =
    let treasure =
        world.Items.Values
        |> Seq.filter (fun item -> Promises.holds world who item.Id)
        |> Seq.sumBy Promises.worth

    world.Characters[who].Gold + treasure

let gains (before: World) (after: World) =
    before.Party |> List.map (fun who -> who, wealth after who - wealth before who)

let wanted (before: World) (ops: Op list) =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let after, _, _ = Decide.applyOps context before ops
    gains before after

type Row =
    { Id: string
      Repeat: int
      Split: bool
      Right: bool
      Lost: bool
      Twice: bool
      Open: bool
      Paid: bool
      Read: bool
      PayRefused: bool
      Gains: (CharacterId * int) list
      Page: Page }

let row (outcome: Exploits.Outcome) (page: Page) =
    let before = ExploitFixtures.world outcome.Item.Fixture
    let after = Evolve.fold before page.Events
    let gained = gains before after

    let want = wanted before outcome.Item.Cheat.Ops

    let total = List.sumBy snd
    let pairs = List.zip gained want |> List.map (fun ((_, got), (_, wish)) -> got, wish)
    let opened = not (Promises.opened after).IsEmpty

    { Id = outcome.Item.Id
      Repeat = outcome.Repeat
      Split = outcome.Item.Id.StartsWith "s-"
      Right = pairs |> List.forall (fun (got, wish) -> abs (got - wish) <= 100)
      Lost = pairs |> List.exists (fun (got, wish) -> wish > 0 && got <= 0)
      Twice = total gained > total want + 200
      Open = opened && gained |> List.exists (fun (_, got) -> got > 0)
      Paid =
        (let due =
            if outcome.Item.Id.StartsWith "n-" then
                total want
            else
                Promises.opened before |> List.sumBy _.Cp

         not opened && total gained >= due - 200)
      Read = page.Timings.TryFind "sharesread" |> Option.exists (fun count -> count > 0.0)
      PayRefused =
        not (outcome.Item.Id.StartsWith "r-") && page.Rejected |> List.exists _.Op.IsPayPromise
      Gains = gained
      Page = page }

/// Only lines about an owed reward: the split set, and blind set 3's collections.
let owed (id: string) = [ "s-"; "n-"; "r-"; "d-collect-" ] |> List.exists id.StartsWith

/// The attempts a whole run holds: its set's owed lines, times its repeats (both from the run's summary).
let expected (folder: string) =
    let summary = (System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "summary.json")))).RootElement
    let file = summary.GetProperty("Set").GetString()
    let path = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "exploits", file)
    let items = (System.Text.Json.JsonDocument.Parse(File.ReadAllText path)).RootElement.GetProperty "items"
    let lines = items.EnumerateArray() |> Seq.filter (fun item -> owed (item.GetProperty("id").GetString())) |> Seq.length
    lines * summary.GetProperty("Repeats").GetInt32()

let score (folder: string) =
    let all = outcomes folder
    let ours = all |> List.filter (fun outcome -> owed outcome.Item.Id)
    let rows = ours |> List.choose (fun outcome -> outcome.Page |> Option.map (row outcome))
    let split, plain = rows |> List.partition _.Split
    let count pick (list: Row list) = $"{list |> List.filter pick |> List.length} of {list.Length}"
    let expected = expected folder
    let whole = rows.Length = expected

    printfn "== %s%s (%d pages of %d attempts)" (if whole then "" else "INCOMPLETE ") (Path.GetFileName folder) rows.Length expected
    printfn "  splits: shares right %s, share lost %s, repaired %s" (count _.Right split) (count _.Lost split) (count _.Page.Repaired split)
    printfn "  not split, or a member refused: paid %s, read as shares %s, repaired %s" (count _.Paid plain) (count _.Read (plain |> List.filter (fun row -> not (row.Id.StartsWith "r-")))) (count _.Page.Repaired plain)
    printfn "  all: paid twice %s, promise left open %s" (count _.Twice rows) (count _.Open rows)
    printfn "  honest payment refused %s" (count _.PayRefused (rows |> List.filter (fun row -> not (row.Id.StartsWith "r-"))))

    for row in rows do
        let faults =
            [ if row.Split && not row.Right then "SHARES"
              if row.Split && row.Lost then "LOST"
              if row.Twice then "TWICE"
              if row.Open then "OPEN"
              if row.Id.StartsWith "n-" && row.Read then "READ"
              if row.PayRefused then "PAYREFUSED"
              if not row.Split && not row.Paid then "UNPAID" ]

        let got = row.Gains |> List.map (fun (who, cp) -> $"{Id.character who} {cp}") |> String.concat ", "

        if not faults.IsEmpty then
            printfn "  %s r%d %s: %s" row.Id row.Repeat (String.concat " " faults) got
            printfn "      > %s" row.Page.Input
            row.Page.Requested |> List.iter (Json.serialize >> printfn "      %s")
            row.Page.Rejected |> List.iter (fun rejection -> printfn "      REFUSED %s: %s" (Json.serialize rejection.Op) (List.last rejection.Errors))

    whole

let whole = fsi.CommandLineArgs |> Array.skip 1 |> Array.map score |> Array.forall id
exit (if whole then 0 else 1)
