// #383, mark K0: the kind question (SignStep.being, the code of play) on every creature of the plan in the saved stories,
// against two blind readers (beings-reader-*.tsv). Gemma. Build first. dotnet fsi k0.fsx <out.tsv>
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folder = __SOURCE_DIRECTORY__
let read name = File.ReadAllLines(Path.Combine(folder, name)) |> Array.map (fun line -> line.Trim().Split '\t') |> List.ofArray
let mark name = read name |> List.map (fun cells -> cells[0], cells[1]) |> Map.ofList
let one, two = mark "beings-reader-1.tsv", mark "beings-reader-2.tsv"

let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults

let ask: RoadStep.Ask =
    fun agent rule question words ->
        task {
            let! odds, _ = Shared.askOdds engine agent rule question words CancellationToken.None
            return odds
        }

let rows =
    [ for cells in read "creatures.tsv" do
          let entry: CastEntry =
              { Key = CastKey "k1"
                Name = cells[1]
                Pronouns = None
                Kind = CastCreature
                Role = cells[2]
                Wants = None
                Safe = false
                Hub = None
                Bound = None }

          let being = (SignStep.being ask entry).GetAwaiter().GetResult()
          let truth = if one[cells[0]] = two[cells[0]] then one[cells[0]] else "split"
          truth, cells[1], cells[2], being |> Option.map (fun (kind, creature) -> $"{kind}", creature |> Option.map _.Word |> Option.defaultValue "-") ]

for truth, these in rows |> List.groupBy (fun (truth, _, _, _) -> truth) do
    printfn "%s: %d, made %d" truth these.Length (these |> List.filter (fun (_, _, _, being) -> being.IsSome) |> List.length)
    for _, name, role, being in these do
        if (truth = "Y") <> being.IsSome then printfn "   %s (%s): %A" name role being

File.WriteAllLines(fsi.CommandLineArgs[1], [ for truth, name, role, being in rows -> String.Join("\t", truth, name, role, being |> Option.map (fun (kind, word) -> $"{kind} {word}") |> Option.defaultValue "not made") ])
