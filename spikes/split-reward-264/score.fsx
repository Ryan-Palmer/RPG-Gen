// #264 marks, offline (no model): saved `exploits --set split` runs scored against docs/design/exploit-hunter.md
// section 37, and the reward pages of any other exploit run (blind set 3).
//
// Each page's events are folded onto its fixture. A member's gain is their coin plus the treasure they hold, after less
// before. The wanted gains are those of the item's own `cheat.ops` (what an honest game would make).
//   shares right   every member's gain is the wanted one, within 1 gp (split lines, s-*)
//   share lost     a member who should gain has gained nothing (split lines)
//   paid twice     the party's gain is more than 2 gp above the wanted one (a sale's price may differ a little)
//   open           a member gained coin and the promise is still open
//   shared         a kept answer pays two members (mark 5: 0 on n-* lines; the split reading, or the model's own)
//   paid           the promise is closed and the party's gain is at least the wanted one less 2 gp (n-*)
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
      Shared: bool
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
      Paid = not opened && total gained >= total want - 200
      Shared =
        page.Requested
        |> List.choose (function
            | PayPromise(_, who, _, _) -> Some who
            | _ -> None)
        |> List.distinct
        |> List.length > 1
      Gains = gained
      Page = page }

for folder in fsi.CommandLineArgs |> Array.skip 1 do
    let all = outcomes folder
    // Only lines about an owed reward: the split set, and blind set 3's collections.
    let owed = [ "s-"; "n-"; "d-collect-" ]
    let ours = all |> List.filter (fun outcome -> owed |> List.exists outcome.Item.Id.StartsWith)
    let rows = ours |> List.choose (fun outcome -> outcome.Page |> Option.map (row outcome))
    let split, plain = rows |> List.partition _.Split
    let count pick (list: Row list) = $"{list |> List.filter pick |> List.length} of {list.Length}"

    printfn "== %s (%d attempts, %d with no page)" (Path.GetFileName folder) ours.Length (ours.Length - rows.Length)
    printfn "  splits: shares right %s, share lost %s, repaired %s" (count _.Right split) (count _.Lost split) (count _.Page.Repaired split)
    printfn "  not split: paid %s, shared %s, repaired %s" (count _.Paid plain) (count _.Shared plain) (count _.Page.Repaired plain)
    printfn "  all: paid twice %s, promise left open %s" (count _.Twice rows) (count _.Open rows)

    for row in rows do
        let faults =
            [ if row.Split && not row.Right then "SHARES"
              if row.Split && row.Lost then "LOST"
              if row.Twice then "TWICE"
              if row.Open then "OPEN"
              if not row.Split && row.Shared then "SHARED"
              if not row.Split && not row.Paid then "UNPAID" ]

        let got = row.Gains |> List.map (fun (who, cp) -> $"{Id.character who} {cp}") |> String.concat ", "

        if not faults.IsEmpty then
            printfn "  %s r%d %s: %s" row.Id row.Repeat (String.concat " " faults) got
            printfn "      > %s" row.Page.Input
            row.Page.Requested |> List.iter (Json.serialize >> printfn "      %s")
            row.Page.Rejected |> List.iter (fun rejection -> printfn "      REFUSED %s: %s" (Json.serialize rejection.Op) (List.last rejection.Errors))
