/// #599: one bit turned at random in a page line of saved stories: does it read, and does TurnedBit bring it back to the letter? No model.
/// dotnet fsi -I <folder with the built Server DLLs> spikes/damaged-599/bits.fsx <folder of stories, as random.fsx writes them> < /dev/null
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

eprintfn "start"
let rng = Random 12

let files =
    Directory.EnumerateFiles(fsi.CommandLineArgs[1], "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.filter (fun f -> FileInfo(f).Length > 0L)
    |> Seq.toArray

let isJson (l: string) =
    try
        (use d = Text.Json.JsonDocument.Parse l in true)
    with _ ->
        false

let words (l: string) = Regex.Matches(l, "\"([^\"\\\\]{1,40})\"") |> Seq.map (fun m -> m.Groups[1].Value) |> Set.ofSeq

let turned (line: string) =
    let bytes = Text.Encoding.UTF8.GetBytes line
    let at = rng.Next bytes.Length
    bytes[at] <- bytes[at] ^^^ (1uy <<< rng.Next 7)
    Text.Encoding.UTF8.GetString bytes

let outcomes =
    [ for _ in 1..3000 do
          let lines = File.ReadAllLines files[rng.Next files.Length]
          let at = rng.Next lines.Length
          let bad = turned lines[at]

          if bad <> lines[at] then
              match Json.deserialize<Page> bad with
              | Ok page ->
                  let whole = Json.serialize (Json.deserialize<Page> lines[at] |> Result.defaultWith failwith)

                  let now =
                      try
                          Json.serialize page
                      with error ->
                          "BROKEN " + error.Message

                  let i = Seq.zip bad lines[at] |> Seq.tryFindIndex (fun (a, b) -> a <> b) |> Option.defaultValue 0

                  let what =
                      if now = whole then "reads, same"
                      elif now.StartsWith "BROKEN" then "reads, BROKEN"
                      elif now.Length = whole.Length then "reads, a letter or number other"
                      else "reads, something gone"

                  yield
                      what,
                      0,
                      0L,
                      bad.Substring(max 0 (i - 50), min 90 (bad.Length - max 0 (i - 50)))
                      + (if now.StartsWith "BROKEN" then now else "")
              | Error _ when not (isJson bad) -> yield "not JSON", 0, 0L, ""
              | Error why ->
                  let others = lines |> Seq.indexed |> Seq.filter (fun (i, _) -> i <> at) |> Seq.map snd |> Seq.toList
                  let clock = Diagnostics.Stopwatch.StartNew()

                  let what =
                      match
                          TurnedBit.mend
                              (OtherBuilds.names<Page>()).Contains
                              (fun text -> (Json.deserialize<Page> text).IsOk)
                              why
                              others
                              bad
                      with
                      | Some one when one = lines[at] -> "MENDED to the letter"
                      | Some _ -> "MENDED OTHERWISE"
                      | None -> "not mended"

                  let i = Seq.zip bad lines[at] |> Seq.tryFindIndex (fun (a, b) -> a <> b) |> Option.defaultValue 0
                  let why = bad.Substring(max 0 (i - 40), min 80 (bad.Length - max 0 (i - 40))) + " | " + why
                  yield what, 1, clock.ElapsedMilliseconds, why.Substring(0, min 200 why.Length) ]

outcomes |> List.countBy (fun (w, _, _, _) -> w) |> List.iter (printfn "%A")
let tried = outcomes |> List.filter (fun (_, n, _, _) -> n > 0)

printfn
    "unknown words %d avg %d max; ms %d avg %d max"
    (tried |> List.averageBy (fun (_, n, _, _) -> float n) |> int)
    (tried |> List.map (fun (_, n, _, _) -> n) |> List.max)
    (tried |> List.averageBy (fun (_, _, m, _) -> float m) |> int)
    (tried |> List.map (fun (_, _, m, _) -> m) |> List.max)

outcomes
|> List.filter (fun (w, _, _, _) ->
    w = "not mended"
    || w = "ambiguous"
    || w = "reads, BROKEN"
    || w = "reads, something gone"
    || w = "MENDED OTHERWISE")
|> List.sortBy (fun (w, _, _, _) -> w)
|> List.truncate 60
|> List.iter (fun (w, n, _, why) -> printfn "%s %d %s" w n (why.Replace("\n", " ")))
