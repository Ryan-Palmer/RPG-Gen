/// The blind set (page-place-2.md): pages of the 20 whole stories of log-behind-2.md, whose places blind readers had named on 31 December, before
/// Needs the code of commit d4d18655d (PagePlace, PagePlaceStep): the question is parked and its code is not in the app.
/// this question was thought of. No model. None of them is of evenings 7 to 9.
///   dotnet fsi spikes/page-place-2/draw.fsx <folder with read-S<n>.tsv and second-S<n>.tsv> <blind.tsv>
/// Of the pages on which the question is asked: WRONG, the readers have all heroes at another known place than the log; STAY, at the log's
/// place, parted, or on the way. Where two readers read the story both must say so. By a hash, at most four of one stretch or twelve of one story; 30 of each.
#load "../log-behind/drawn.fsx"
open System
open System.IO
open RPGGen.Core
open Drawn
let folder, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let bare (name: string) = name.Trim().ToLowerInvariant().Replace("the ", "")
let rows file =
    if not (File.Exists file) then Map.empty else
    File.ReadAllLines file |> Array.map (fun line ->
        let cells = line.Split '\t'
        int cells[1], cells[2 .. cells.Length - 3] |> Array.filter (fun cell -> cell <> "" && cell <> "-") |> Array.map bare |> Array.distinct) |> Map.ofArray
let asFirst (page: Page) = { page with Arced = None; Plotted = None; Asides = None; Counter = None }
let hash (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes $"page-place-2 {text}"))

let judged =
    [ for index, (name, pages) in List.indexed whole do
          let story = $"S{index + 1:D2}"
          let first, second = rows (Path.Combine(folder, $"read-{story}.tsv")), rows (Path.Combine(folder, $"second-{story}.tsv"))
          let mutable stretch, wasWrong = 0, false
          for index in 1 .. pages.Length - 1 do
              let upTo = List.take index pages @ [ asFirst pages[index] ]
              let world = Evolve.ofPages upTo
              let log = world.PartyLocation
              // The place that the readers name, as the log's own id: several of one name are no clear label.
              let read (answers: Map<int, string array>) =
                  match answers.TryFind pages[index].Number with
                  | Some [| one |] when one.StartsWith "at " ->
                      match world.Locations.Values |> Seq.filter (fun place -> bare place.Name = one.Substring 3) |> List.ofSeq with
                      | _ when bare world.Locations[log].Name = one.Substring 3 -> Some("stay", log)
                      | [ place ] -> Some("wrong", place.Id)
                      | _ -> None
                  | Some _ -> Some("stay", log)
                  | None -> None
              let mark = if second.IsEmpty then read first elif read first = read second then read first else None
              let isWrong = mark |> Option.exists (fun (kind, _) -> kind = "wrong")
              if isWrong && not wasWrong then stretch <- stretch + 1
              wasWrong <- isWrong
              match mark with
              | Some(kind, place) ->
                  let choices = PagePlace.choices upTo
                  {| Story = story; Name = name; Page = pages[index].Number; Kind = kind; Log = Id.location log; Right = Id.location place
                     Stretch = (if isWrong then stretch else 1000 + index); Asked = not choices.IsEmpty; Offered = List.contains (PagePlace.At place) choices |}
              | None -> () ]

for kind in [ "wrong"; "stay" ] do
    let all = judged |> List.filter (fun row -> row.Kind = kind)
    printfn "%s: %d pages, asked on %d, the right place offered on %d" kind all.Length (all |> List.filter _.Asked |> List.length) (all |> List.filter _.Offered |> List.length)

let drawnOf kind =
    judged
    |> List.filter (fun row -> row.Kind = kind && row.Asked)
    |> List.sortBy (fun row -> hash $"{row.Name} {row.Page}")
    |> List.fold (fun (kept: {| Story: string; Name: string; Page: int; Kind: string; Log: string; Right: string; Stretch: int; Asked: bool; Offered: bool |} list) row ->
        let same = kept |> List.filter (fun other -> other.Story = row.Story)
        if kept.Length = 30 || same.Length >= 12 || (same |> List.filter (fun other -> other.Stretch = row.Stretch)).Length >= 4 then kept else kept @ [ row ]) []

let lines =
    [ for row in drawnOf "wrong" @ drawnOf "stay" ->

          String.concat "\t" [ row.Story; "1"; string row.Page; row.Kind; row.Log; row.Right ] ]
File.WriteAllText(out, String.concat "\n" lines + "\n")
printfn "%d drawn, %d stories" lines.Length (lines |> List.map (fun line -> line.Split('\t')[1]) |> List.distinct |> List.length)
