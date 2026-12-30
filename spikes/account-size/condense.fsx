/// Does the chronicler keep to its size when it is told how long the account it was given is? Only for an account over the
/// limit, which code wrote or added to (#269): every other request stays as it is. Cases: every saved story since 22 December, at each due point
/// whose last entry is over the limit; the same request counts once. Needs LM Studio with Gemma, through .run/gpu.sh.
/// Answers are story text: they go to the given file, outside the repository.
///   dotnet fsi spikes/account-size/condense.fsx <evals/runs> <answers out> [--count]
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out, countOnly =
    match fsi.CommandLineArgs |> List.ofArray |> List.tail with
    | [ runs; out ] -> runs, out, false
    | [ runs; out; "--count" ] -> runs, out, true
    | _ -> failwith "usage: condense.fsx <evals/runs> <answers out> [--count]"

let limit = 1600
let atMost = 60

let words (text: string) =
    text.Split([| ' '; '\n' |], StringSplitOptions.RemoveEmptyEntries).Length

let ending = "Write the chronicle with these pages folded in."

/// The new request: the size of the account given, and what to do about it.
let told (account: string) (request: string) =
    if not (request.EndsWith ending) then
        failwith "the request ends otherwise"

    request
    + $"\nThe chronicle so far has {words account} words, which is too long. Your WholeStory has at most 200 words in all: tell each old event in a few words, and leave out what no later page needs."

let cases =
    Directory.GetDirectories runs
    |> Array.sortDescending
    |> Array.filter (fun run ->
        let name = Path.GetFileName run

        String.CompareOrdinal(name, "20261222") > 0
        && not (name.Contains "blind")
        && not (name.Contains "sheet")
        && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect (fun run ->
        match
            (try
                StoryJudge.readStories run
             with error ->
                 Error error.Message)
        with
        | Error _ -> []
        | Ok stories ->
            [ for story in stories do
                  let pages = List.ofSeq story.Pages

                  for page in pages do
                      let before = pages |> List.filter (fun other -> other.Number <= page.Number)

                      // As it was asked: without the entry that came of it.
                      let asked =
                          before
                          |> List.map (fun other ->
                              if other.Number = page.Number then { other with Chronicle = None } else other)

                      match page.Chronicle, Slice.latestChronicle asked with
                      | Some _, Some(_, previous) when previous.WholeStory.Length > limit && TablePrompts.chronicleDue asked ->
                          let world = Evolve.ofPages asked
                          let party = world.Party |> List.map (fun id -> world.Characters[id].Name)
                          let request = TablePrompts.chronicleUser world.Bible.Title party asked
                          previous.WholeStory, asked, request
                      | _ -> () ])
    |> Seq.distinctBy (fun (_, _, request) -> request)
    |> List.ofSeq
    |> List.sortBy (fun (previous, _, _) -> previous.Length)

/// Spread over the lengths.
let chosen =
    if cases.Length <= atMost then
        cases
    else
        [ for index in 0 .. atMost - 1 -> cases[index * cases.Length / atMost] ]

printfn "%d cases, %d asked; accounts of %d to %d letters" cases.Length chosen.Length (let (a, _, _) = List.head cases in a.Length) (let (a, _, _) = List.last cases in a.Length)

if not countOnly then
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "before the account's size").Result
    printfn "mode %s" (ModelGuard.modeName mode)

    let ask arm (previous: string) pages (request: string) =
        (ModelGuard.ensure (ModelGuard.live mode) "before an account").Wait()
        let reply = (TableCalls.chronicle engine request CancellationToken.None).Result
        let isKept = reply |> Result.bind (TablePrompts.tidyChronicle pages) |> Result.isOk
        let length = reply |> Result.map _.WholeStory.Length |> Result.defaultValue 0

        File.AppendAllText(
            out,
            Json.serialize
                {| Arm = arm
                   Previous = previous
                   Kept = isKept
                   Reply = reply |}
            + "\n"
        )

        isKept, length

    let results =
        [ for previous, pages, request in chosen do
              let head = ask "head" previous pages request
              let fresh = ask "new" previous pages (told previous request)
              printfn "%5d letters: head %b %d, new %b %d" previous.Length (fst head) (snd head) (fst fresh) (snd fresh)
              previous.Length, fst head, fst fresh ]

    for name, from, upTo in [ "to 3,100", 0, 3100; "over 3,100", 3101, 100000 ] do
        let some = results |> List.filter (fun (length, _, _) -> length >= from && length <= upTo)
        let kept choose = some |> List.filter choose |> List.length

        printfn "%s: %d cases; kept by head %d, by new %d" name some.Length (kept (fun (_, head, _) -> head)) (kept (fun (_, _, fresh) -> fresh))
