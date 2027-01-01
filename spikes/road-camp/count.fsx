/// Every saved line that goes somewhere and camps, and every one that now takes the long road: what each becomes
/// (docs/design/typed-go.md, "The road and the camp"). No model.
///   dotnet fsi spikes/road-camp/count.fsx <evening folders root> <runs folder>      prints story text: not for the repo
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let evenings, runs = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let stories =
    seq {
        for evening in Directory.GetDirectories evenings do
            for root in [ Path.Combine(evening, "stories"); evening ] do
                for folder in (if Directory.Exists root then Directory.GetDirectories root else [||]) do
                    if File.Exists(Path.Combine(folder, "pages.jsonl")) then
                        match Store.load (Store.StoriesRoot root) (Path.GetFileName folder) with
                        | Ok story -> Path.GetFileName evening, story.Pages
                        | Error _ -> ()

        for run, story in Saved.stories runs do
            if [ "heldout"; "n0"; "going-blind"; "sheet-2" ] |> List.forall (run.Contains >> not) then
                let pages =
                    story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

                $"{run} {story.Scenario}/{story.Seed}", pages
    }

let has (pattern: string) (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)
let camps = has @"\b(camp(s|ing)?|sleep(s|ing)?|night|rest(s|ing)?|bed down)\b"

let goes =
    has @"\b(go|goes|going|walk\w*|head\w*|travel\w*|return\w*|set (off|out)|sets (off|out)|ride\w*|march\w*|road|journey\w*|press\w* on|trek\w*|hike\w*)\b"

let lines =
    [ for name, pages in stories do
          for index in 1 .. pages.Length - 1 do
              let input = pages[index].Input

              let became =
                  if goes input then
                      let told = List.truncate index pages
                      let world = Evolve.ofPages told
                      let plain = PartyMove.setOutFor world input

                      match PartyMove.travelsTo told world input with
                      | Some place when plain.IsNone -> Some $"JOURNEY to {World.placeName world place}"
                      | Some _ -> Some "a journey before"
                      | None when camps input -> Some "as before"
                      | None -> None
                  else
                      None

              match became with
              | Some became ->
                  printfn
                      "%s | %s %d | moved then %b | %s"
                      became
                      name
                      index
                      (pages[index].Events |> List.exists _.IsPartyMoved)
                      input
              | None -> ()

              camps input, became, input ]

printfn "%d lines, %d of them camp" lines.Length (lines |> List.filter (fun (isCamp, _, _) -> isCamp) |> List.length)

for became, found in lines |> List.choose (fun (_, became, input) -> became |> Option.map (fun became -> became, input)) |> List.groupBy fst do
    printfn "TOTAL %s: %d, %d different" became found.Length (found |> List.distinct |> List.length)
