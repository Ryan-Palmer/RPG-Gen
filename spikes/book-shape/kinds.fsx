// docs/design/region-arrival.md: saved moves by kind. No model. From the repository root:
// dotnet fsi spikes/book-shape/next.fsx, then dotnet fsi spikes/book-shape/kinds.fsx
open System.IO
open System.Text.Json

let private here = __SOURCE_DIRECTORY__

let private read (file: string) =
    File.ReadAllLines(Path.Combine(here, file))
    |> Array.choose (fun line ->
        match line.Split '\t' with
        | [| index; first; second |] -> Some(int (index.Trim()), (first.Trim(), second.Trim()))
        | _ -> None)
    |> Map.ofArray

let private join (a: Map<int, string * string>) (b: Map<int, string * string>) =
    Map.fold (fun held key value -> Map.add key value held) a b

let private one = join (read "next-a1.tsv") (read "next-b1.tsv")
let private two = join (read "next-a2.tsv") (read "next-b2.tsv")

let private inputs =
    [ for file in [ "who-gate.json"; "who-gate-more.json" ] do
          let document = JsonDocument.Parse(File.ReadAllText("evals/labelled/" + file))

          for item in document.RootElement.GetProperty("items").EnumerateArray() do
              item.GetProperty("id").GetString(), item.GetProperty("input").GetString() ]
    |> Map.ofList

let private rows =
    JsonDocument.Parse(File.ReadAllText ".run/book-shape/next.json").RootElement.EnumerateArray()
    |> Seq.sortBy (fun row -> row.GetProperty("id").GetString())
    |> List.ofSeq

// "there" only when both readers say so.
let private verdict (first: string) (second: string) =
    if first = "AT" && second = "AT" then "there"
    elif first <> "AT" && second <> "AT" then "not"
    else "unsure"

[ for index, row in List.indexed rows do
      let atMove = verdict (fst one[index]) (fst two[index])

      let atNext =
          if row.GetProperty("leftAtOnce").GetBoolean() then
              "moved on"
          else
              verdict (snd one[index]) (snd two[index])

      inputs[row.GetProperty("id").GetString()], atMove, atNext ]
|> List.groupBy (fun (input, _, _) -> input)
|> List.sortByDescending (snd >> List.length)
|> List.iter (fun (input, cases) ->
    let count pick (value: string) =
        cases |> List.filter (fun case -> pick case = value) |> List.length

    let move = count (fun (_, atMove, _) -> atMove)
    let next = count (fun (_, _, atNext) -> atNext)

    printfn
        "%3d | move: %2d there, %2d not | next: %2d there, %2d not, %2d moved on | %s"
        cases.Length
        (move "there")
        (move "not")
        (next "there")
        (next "not")
        (next "moved on")
        input)
