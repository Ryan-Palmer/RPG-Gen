/// #599: a name on one page changed as another build may change it: TurnedBit must leave the line closed. No model.
/// dotnet fsi -I <folder with the built Server DLLs> spikes/damaged-599/foreign.fsx <folder of stories, as random.fsx writes them> < /dev/null
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

eprintfn "start"
let rng = Random 5

let files =
    Directory.EnumerateFiles(fsi.CommandLineArgs[1], "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.filter (fun f -> FileInfo(f).Length > 0L)
    |> Seq.toArray

let names (l: string) =
    Regex.Matches(l, "\"((?:[^\"\\\\]|\\\\.)*)\"")
    |> Seq.filter (fun m ->
        let v = m.Groups[1].Value in v.Length > 2 && v.Length < 30 && Seq.forall Char.IsAsciiLetter v)
    |> Seq.map (fun m -> m.Groups[1])
    |> Seq.toArray
// What another build may do to a name on one page: another word, a letter more, a letter less, a letter other, two letters changed about.
let letter () = char (int 'a' + rng.Next 26)

let changes: (string * (string -> string)) list =
    [ "another word", (fun n -> n.Substring(0, n.Length / 2) + String(Array.init 4 (fun _ -> letter ())))
      "a letter more", (fun n -> n.Insert(rng.Next(1, n.Length), string (letter ())))
      "a letter less", (fun n -> n.Remove(rng.Next(1, n.Length), 1))
      "one letter other", (fun n -> let i = rng.Next(1, n.Length) in n.Remove(i, 1).Insert(i, string (letter ())))
      "swapped",
      (fun n ->
          let i = rng.Next(1, n.Length) in n.Substring(0, i - 1) + string n[i] + string n[i - 1] + n.Substring(i + 1)) ]

let reads (t: string) = (Json.deserialize<Page> t).IsOk

for what, change in changes do
    let told =
        [ for _ in 1..500 do
              let lines = File.ReadAllLines files[rng.Next files.Length] |> Array.toList
              let at = rng.Next lines.Length
              let all = names lines[at]
              let name = all[rng.Next all.Length]
              let text = change name.Value
              let line = lines[at].Remove(name.Index, name.Length).Insert(name.Index, text)

              match Json.deserialize<Page> line with
              | Ok _ -> ()
              | Error why ->
                  let clock = Diagnostics.Stopwatch.StartNew()

                  let mended =
                      TurnedBit.mend (OtherBuilds.names<Page>()).Contains reads why (List.removeAt at lines) line

                  yield
                      (match mended with
                       | None -> "stays closed"
                       | Some m when m = lines[at] -> $"mended back"
                       | Some _ -> "MENDED OTHERWISE"),
                      clock.ElapsedMilliseconds,
                      $"{name.Value} -> {text}" ]

    let count w = told |> List.filter (fun (o, _, _) -> o = w) |> List.length

    printfn
        "%-17s unread %d: closed %d, mended back %d, otherwise %d; ms %.0f avg %d max | %s"
        what
        told.Length
        (count "stays closed")
        (count "mended back")
        (count "MENDED OTHERWISE")
        (told |> List.averageBy (fun (_, m, _) -> float m))
        (told |> List.map (fun (_, m, _) -> m) |> List.max)
        (told
         |> List.filter (fun (o, _, _) -> o <> "stays closed")
         |> List.map (fun (_, _, t) -> t)
         |> List.truncate 6
         |> String.concat ", ")
