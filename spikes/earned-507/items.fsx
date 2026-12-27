// The lines of step A (#507), from the spots and the writers' lines. No model.
//   dotnet fsi spikes/earned-507/items.fsx <spots.jsonl> <lines.tsv> <how many spots, 0 for all> <out folder> <name>
// Three kinds: `ask` and `other` as written, `none` what the saved story's player wrote next. Writes <name>-items.jsonl (the
// labels blank: a line is one that asks when the labellers say so) and <name>-label.md, in an order of its own, with no kind.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Spot =
    { Id: string
      Run: string
      Story: string
      Truth: string
      People: string list
      Next: string option
      Pages: Page list }

let args = fsi.CommandLineArgs
let wanted, out, name = int args[3], args[4], args[5]

let lines =
    File.ReadAllLines args[2]
    |> Array.map _.Split('\t')
    |> Array.filter (fun parts -> parts.Length = 4)
    |> Array.map (fun parts -> parts[0], (parts[1], parts[2], parts[3]))
    |> Map.ofArray

let all =
    File.ReadAllLines args[1]
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<Spot> line with
        | Ok spot -> spot
        | Error problem -> failwith problem)

/// One spot of each story first, then the seconds.
let spots =
    all
    |> List.filter (fun spot -> lines.ContainsKey spot.Id)
    |> List.groupBy (fun spot -> spot.Run, spot.Story)
    |> List.collect (fun (_, same) -> same |> List.mapi (fun nth spot -> nth, spot))
    |> List.sortBy fst
    |> List.map snd
    |> fun spots -> if wanted = 0 then spots else List.truncate wanted spots

let item (kind: string) (spot: Spot) (input: string) =
    let world = PlayersView.world spot.Pages (Evolve.ofPages spot.Pages)
    let company = Asked.company world

    // As play would ask it: of those who may answer, and nobody when the words are put to somebody elsewhere.
    let people =
        match Addressed.answerers world company input with
        | Addressed.Only people -> people
        | Addressed.Perhaps people -> people
        | Addressed.AnyoneHere -> company

    {| Id = $"{spot.Id}-{kind}"
       Kind = kind
       Asks = (kind = "ask")
       Truth = spot.Truth
       People = people |> List.map _.Name
       Page = (List.last spot.Pages).Narration
       Input = input |}

let items =
    [ for spot in spots do
          let _, ask, other = lines[spot.Id]
          item "ask" spot ask
          item "other" spot other
      let saved = all |> List.choose (fun spot -> spot.Next |> Option.map (fun next -> spot, next))
      for spot, next in (if wanted = 0 then saved else List.truncate wanted saved) do
          item "none" spot next ]

File.WriteAllLines(Path.Combine(out, $"{name}-items.jsonl"), items |> List.map Json.serialize)
File.WriteAllLines(Path.Combine(out, $"{name}-spots.txt"), spots |> List.map _.Id)

let hash (text: string) = text |> Seq.fold (fun (sum: uint32) letter -> sum * 31u + uint32 letter) 7u

let sheet =
    items
    |> List.sortBy (fun item -> hash item.Input)
    |> List.mapi (fun index item ->
        let spot = all |> List.find (fun spot -> item.Id.StartsWith(spot.Id + "-"))
        let people = String.concat "; " spot.People
        {| Case = $"L{index + 1}"; Id = item.Id; Text = $"# L{index + 1}\nTRUTH: {item.Truth}\nPEOPLE THERE: {people}\n\nLAST PAGE: {item.Page.Trim()}\n\nTHE PLAYER WRITES: {item.Input}\n\n" |})

File.WriteAllText(Path.Combine(out, $"{name}-label.md"), sheet |> List.map _.Text |> String.concat "")
File.WriteAllLines(Path.Combine(out, $"{name}-label-key.tsv"), sheet |> List.map (fun case -> $"{case.Case}\t{case.Id}"))
printfn $"{items |> List.countBy _.Kind}; nobody to ask: {items |> List.filter _.People.IsEmpty |> List.map _.Id}"
