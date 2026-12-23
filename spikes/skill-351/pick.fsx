// #351: picks the lines of the seen and blind sets from saved story pages since 16 Dec: by the kind the Interpreter wrote
// then, at random (fixed seed), each input once, and half of each kind to each set. Writes them without the kind, in a mixed
// order, for the readers who label them. No model.
//   dotnet fsi spikes/skill-351/pick.fsx <runs folder> <out folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

/// How many lines of each kind, over both sets.
let wanted =
    [ "plain", 160; "body", 60; "other", 40; "none", 60 ]

let kindOf (kind: ActionKind) =
    match kind with
    | Check(_, AbilityCheck _, _, _, _) -> Some "plain"
    | Check(_, SkillCheck(Athletics | Acrobatics), _, _, _) -> Some "body"
    | Check(_, SkillCheck(Stealth | SleightOfHand | Survival | Arcana | Performance | Religion | History), _, _, _) -> Some "other"
    | NoRoll _ -> Some "none"
    | _ -> None

let rng = System.Random 351
let oneLine (text: string) = text.Replace('\t', ' ').Replace("\r", "").Replace('\n', ' ')

let found =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder |> string
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && System.String.CompareOrdinal(run, "20261216") >= 0 then
              match Images.readSet file with
              | Error _ -> ()
              | Ok read ->
                  for name, seed, pages in read do
                      for before, page in List.pairwise pages do
                          match page.Round, page.Interpreted |> Option.map _.Answer with
                          | None, Some actions ->
                              for actor, own in actions |> List.groupBy _.Actor do
                                  match own |> List.map (_.Kind >> kindOf) with
                                  | [ Some kind ] ->
                                      let text = oneLine before.Narration
                                      let tail = text.Substring(max 0 (text.Length - 500))
                                      let inParty () = (pages |> List.filter (fun earlier -> earlier.Number < page.Number) |> Evolve.ofPages).Party |> List.contains actor
                                      kind, $"{run}\t{name}/{seed}\t{page.Number}\t{Id.character actor}", oneLine page.Input, tail, inParty
                                  | _ -> ()
                          | _ -> () ]
    |> List.distinctBy (fun (_, where, input, _, _) -> input.ToLowerInvariant(), where.Split('\t')[3])

printfn "%A" (found |> List.countBy (fun (kind, _, _, _, _) -> kind))

let picked =
    [ for kind, count in wanted do
          let lines = found |> List.filter (fun (of', _, _, _, _) -> of' = kind) |> List.toArray
          rng.Shuffle lines
          yield! lines |> Seq.filter (fun (_, _, _, _, inParty) -> inParty ()) |> Seq.truncate count |> Seq.toArray |> Array.indexed |> Array.map (fun (index, line) -> (if index % 2 = 0 then "seen" else "blind"), line) ]

for set in [ "seen"; "blind" ] do
    let lines = picked |> List.filter (fun (of', _) -> of' = set) |> List.map snd |> List.toArray
    rng.Shuffle lines
    File.WriteAllLines(Path.Combine(out, $"{set}-key.tsv"), lines |> Array.mapi (fun index (kind, where, _, _, _) -> $"{index + 1}\t{where}\t{kind}"))
    File.WriteAllLines(Path.Combine(out, $"{set}-read.tsv"), lines |> Array.mapi (fun index (_, where, input, tail, _) -> $"{index + 1}\t{where.Split('\t')[3]}\t{input}\t{tail}"))
    printfn "%s %d" set lines.Length
