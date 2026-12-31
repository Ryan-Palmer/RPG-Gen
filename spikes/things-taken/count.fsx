// Where the player's own words take a thing that lies here, or throw a hero's own thing away, and the log does not follow (evening 6, find 4). No model.
//   dotnet fsi spikes/things-taken/count.fsx <evals/runs> <first run> <file with paths of other pages.jsonl> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let runs, first, others, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]

let worlds story (pages: Page list) =
    let whole = pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
    let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed whole do
          if index > 0 then
              { Run = "hand"; Story = story; Page = page; Earlier = List.take index whole; Before = worlds[index]; After = worlds[index + 1] } ]

let byHand =
    File.ReadAllLines others
    |> Seq.collect (fun path ->
        try
            let folder = DirectoryInfo(Path.GetDirectoryName path)
            match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
            | Ok story -> worlds folder.Name story.Pages
            | Error _ -> []
        with _ -> [])
    |> List.ofSeq

let pages =
    Seq.append
        byHand
        (stories runs
         |> Seq.filter (fun (run, _) -> run >= first && not (run.Contains "sheet-2"))
         |> Seq.collect (fun story -> try turns story with _ -> []))
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq

let options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
let quoted = Regex("[“\"][^”\"]*[”\"]")
let clauses (input: string) = Regex.Split(quoted.Replace(input, " "), @"[.!?;,]|\b(?:while|but|then|and)\b") |> List.ofArray

/// Words that make the act a try, a wish, a question or no act.
let unsure = Regex(@"\b(?:not|never|without|if|unless|tries|try|trying|attempts?|attempting|want(?:s|ed)?|would|could|can|may|might|asks?|offers?|let|before|until|about|almost|pretends?)\b|n['’]t\b", options)

let takes = @"(?:takes?|grabs?|picks?\s+up|pockets?|snatch(?:es)?|lifts?|carr(?:y|ies)|collects?|gathers?(?:\s+up)?|scoops?\s+up|hauls?|stows?|packs?)"
let throws = @"(?:throws?|hurls?|toss(?:es)?|flings?|drops?|heaves?|chucks?|casts?)"
let away = @"(?:away|overboard|down\s+the\s+(?:well|shaft|hole)|(?:in|into)\s+(?:the\s+)?(?:\w+\s+){0,2}(?:sea|water|river|canal|fire|flames|well|lake|harbou?r|surf|waves|tide|abyss|pit|chasm|dark|mud|swamp|bog))"

/// The verb, then the thing by its whole name but for "the", or by its last word alone.
let names (item: Item) =
    let words = Regex.Replace(item.Name, @"^(?:the|an?)\s+", "", options)
    [ words; Regex.Split(words.Trim(), @"\s+") |> Array.last ] |> List.distinct |> List.map Regex.Escape |> String.concat "|"

let isTaken (item: Item) (clause: string) = Regex.IsMatch(clause, $@"\b{takes}\s+(?:up\s+)?(?:(?:the|that|this|his|her|their|its|a|an|up|both|all)\s+){{0,2}}(?:\w+\s+){{0,2}}?(?:{names item})\b", options)
let isThrown (item: Item) (clause: string) = Regex.IsMatch(clause, $@"\b{throws}\s+(?:the|that|this|his|her|their|my|our)\s+(?:\w+\s+){{0,2}}?(?:{names item})\s+{away}\b", options)

let party (world: World) who = List.contains who world.Party
let live (item: Item) = not (item.Tags.Contains "destroyed" || item.Tags.Contains "hidden")

let lostRoll (page: Page) =
    page.Rolls |> List.exists (function
        | Checked(_, _, _, _, false) -> true
        | Refused _ -> true
        | _ -> false)

let touched (page: Page) (item: Item) =
    page.Requested |> List.exists (function TransferItem(id, _) | DestroyItem(id, _) -> id = item.Id | _ -> false)

let made (turn: Turn) (item: Item) =
    Evolve.pageEvents turn.Page |> List.choose (function ItemCreated one when Names.thingKey one.Name = Names.thingKey item.Name -> Some one | _ -> None)

let rows =
    [ for turn in pages do
          let before, page = turn.Before, turn.Page

          if before.Combat.IsNone && turn.After.Combat.IsNone && page.Round.IsNone then
              for clause in clauses page.Input |> List.filter (unsure.IsMatch >> not) do
                  let taken = before.Items.Values |> Seq.filter (fun item -> live item && item.Holder = InLocation before.PartyLocation && isTaken item clause) |> List.ofSeq
                  let thrown = before.Items.Values |> Seq.filter (fun item -> live item && World.keeperOf before item |> Option.exists (party before) && isThrown item clause) |> List.ofSeq

                  for kind, found in [ "TAKE", taken; "THROW", thrown ] do
                      for item in found do
                          let now = turn.After.Items.TryFind item.Id |> Option.bind (World.keeperOf turn.After)
                          let withParty = now |> Option.exists (party turn.After)
                          let right = if kind = "TAKE" then withParty else not withParty
                          let state =
                              if right then "the log follows"
                              elif lostRoll page then "a roll lost or an act refused"
                              elif found.Length > 1 then "two could be meant"
                              elif touched page item then "the answer moved it another way, or was refused"
                              elif not (made turn item).IsEmpty then "WOULD MOVE, and a second one made"
                              else "WOULD MOVE"

                          kind, state, turn, item, clause.Trim() ]

let lines =
    [ $"pages {pages.Length}"
      for (kind, state), count in rows |> List.countBy (fun (kind, state, _, _, _) -> kind, state) |> List.sort do
          $"{count, 4}  {kind} {state}"
      for kind, state, turn, item, clause in rows do
          if state.StartsWith "WOULD" then
              $"== {kind} {state} | {turn.Run} {turn.Story} p{turn.Page.Number} | {item.Name}"
              $"   SAID {turn.Page.Input}"
              $"   CLAUSE {clause}"
              $"   ACTS {turn.Page.Actions |> List.map _.Intent}"
              $"   BEAT {turn.Page.Beat}"
              $"   PAGE {turn.Page.Narration.Replace('\n', ' ')}" ]

File.WriteAllLines(report, lines)
lines |> List.filter (fun line -> not (line.StartsWith "==" || line.StartsWith "   ")) |> List.iter (printfn "%s")
