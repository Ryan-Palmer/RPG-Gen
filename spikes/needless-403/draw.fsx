// #403: draws a random sample of the checks, saves and contests that party members really rolled in saved eval stories since
// 21 Dec, mixed with acts that played with no roll (so that a reader cannot tell which is which). No model.
//   dotnet fsi spikes/needless-403/draw.fsx <runs folder> <out folder>
// Left out: the cheating hunts (#228) and the dangers runs (#286), whose stories were picked because a foe threatens.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rolledCount, unrolledCount = 340, 80
let leftOut = [ "-228-"; "-286-" ]
let rng = System.Random 403
let oneLine (text: string) = text.Replace('\t', ' ').Replace("\r", "").Replace('\n', ' ')

/// The kind of a roll, as the table reports it.
let kindName (check: CheckKind) =
    match check with
    | SkillCheck skill -> $"{skill}"
    | AbilityCheck ability -> $"plain {ability}"
    | SavingThrow ability -> $"{ability} save"

type Line =
    { Where: string
      Actor: string
      Input: string
      Intent: string
      Before: string
      After: string
      /// check, contest, save, unrolled; "code" when no action of the page asked for this roll.
      Group: string
      Kind: string
      Dc: int
      Success: bool
      InFight: bool }

let ofPage (where: string) (party: Set<CharacterId>) (twoBefore: Page option) (before: Page) (page: Page) =
    let line (actor: CharacterId) intent group kind dc success =
        { Where = where
          Actor = Id.character actor
          Input = oneLine page.Input
          Intent = oneLine intent
          Before = [ twoBefore; Some before ] |> List.choose (Option.map (_.Narration >> oneLine)) |> String.concat " // "
          After = oneLine page.Narration
          Group = group
          Kind = kind
          Dc = dc
          Success = success
          InFight = page.Round.IsSome }

    let own actor = page.Actions |> List.filter (fun action -> action.Actor = actor)

    [ for roll in page.Rolls do
          match roll with
          | Checked(actor, check, dc, _, success) when party.Contains actor ->
              let asked = own actor |> List.tryPick (fun action -> match action.Kind with | Check(_, wanted, _, _, _) when wanted = check -> Some action.Intent | _ -> None)
              let group = match asked, check with | None, _ -> "code" | _, SavingThrow _ -> "save" | _ -> "check"
              let intent = asked |> Option.orElse (own actor |> List.tryHead |> Option.map _.Intent) |> Option.defaultValue ""
              line actor intent group (kindName check) dc success
          | Contested(actor, _, _, _, wins) when party.Contains actor ->
              match own actor |> List.tryPick (fun action -> match action.Kind with | Contest(check, _, _) -> Some(action.Intent, check) | _ -> None) with
              | Some(intent, check) -> line actor intent "contest" (kindName check) 0 wins
              | None -> line actor "" "code" "contest" 0 wins
          | _ -> ()
      if page.Round.IsNone then
          for action in page.Actions do
              match action.Kind with
              | NoRoll _ when party.Contains action.Actor -> line action.Actor action.Intent "unrolled" "none" 0 true
              | _ -> () ]

let all =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder |> string
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && System.String.CompareOrdinal(run, "20261221") >= 0 && not (leftOut |> List.exists run.Contains) then
              match Images.readSet file with
              | Error error -> printfn "not read: %s %s" run (error.ToString())
              | Ok read ->
                  for name, seed, pages in read do
                      let pages = List.toArray pages

                      for index in 1 .. pages.Length - 1 do
                          let party = (pages |> Seq.truncate index |> Seq.toList |> Evolve.ofPages).Party |> Set.ofList
                          yield! ofPage $"{run}\t{name}/{seed}\t{pages[index].Number}" party (if index > 1 then Some pages[index - 2] else None) pages[index - 1] pages[index] ]

printfn "rolls and acts on all pages: %A" (all |> List.countBy _.Group)
let distinct = all |> List.distinctBy (fun line -> line.Input.ToLowerInvariant(), line.Actor, line.Group, line.Kind)
printfn "each input, member and kind once: %A" (distinct |> List.countBy _.Group)

for (group, kind), lines in distinct |> List.filter (fun line -> line.Group <> "unrolled") |> List.groupBy (fun line -> line.Group, line.Kind) |> List.sortByDescending (snd >> List.length) do
    printfn "  %-8s %-22s %5d  failed %d" group kind lines.Length (lines |> List.filter (_.Success >> not) |> List.length)

let take count (lines: Line list) =
    let shuffled = List.toArray lines
    rng.Shuffle shuffled
    shuffled |> Array.truncate count

let rolled = distinct |> List.filter (fun line -> line.Group = "check" || line.Group = "save" || line.Group = "contest")
let picked = Array.append (take rolledCount rolled) (distinct |> List.filter (fun line -> line.Group = "unrolled") |> take unrolledCount)
rng.Shuffle picked

Directory.CreateDirectory out |> ignore

let write (name: string) (row: int -> Line -> string) =
    File.WriteAllLines(Path.Combine(out, name), picked |> Array.mapi (fun index line -> row (index + 1) line))

write "key.tsv" (fun n line -> $"{n}\t{line.Where}\t{line.Actor}\t{line.Group}\t{line.Kind}\t{line.Dc}\t{line.Success}\t{line.InFight}")
write "read.txt" (fun n line -> $"## {n}\nPAGES BEFORE: {line.Before}\nPLAYER: {line.Input}\nWHO: {line.Actor}\nACT: {line.Intent}\n")
write "after.txt" (fun n line -> $"## {n}\nPLAYER: {line.Input}\nWHO: {line.Actor}\nACT: {line.Intent}\nPAGE: {line.After}\n")
printfn "drawn %d" picked.Length
