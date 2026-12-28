// By code, for every row of collect.fsx: how the log came to have the person where it does, what the answer itself
// wrote for them, and the harm. Fixed before the readers' answers were opened. STAY is the control.
//   dotnet fsi spikes/log-behind/measure.fsx <rows.json> <measures.tsv>
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let from, into = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let says (name: string) (text: string) = text.Contains(name, StringComparison.OrdinalIgnoreCase)
let wanted =
    [ for row in (JsonDocument.Parse(File.ReadAllText from)).RootElement.EnumerateArray() do
          let text (name: string) = row.GetProperty(name).GetString() |> string
          (text "Run", text "Story"), (row.GetProperty("Page").GetInt32(), text "Id", text "Kind", text "Hash") ]
    |> List.groupBy fst |> List.map (fun (key, some) -> key, List.map snd some) |> Map.ofList
let lines =
    [ for run in wanted.Keys |> Seq.map fst |> Seq.distinct do
          match StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
          | Error _ -> ()
          | Ok found ->
              for one in found do
                  match wanted.TryFind(run, $"{one.Scenario}/{one.Seed}") with
                  | None -> ()
                  | Some rows ->
                      let worlds = one.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail |> Array.ofList
                      let pages = Array.ofList one.Pages
                      for number, idText, kind, hash in rows do
                          let id = CharacterId idText
                          let person = worlds[number].Characters[id]
                          let at index = worlds[index].Characters.TryFind id
                          let apart index = at index |> Option.exists (fun who -> who.Location <> worlds[index].PartyLocation)
                          let beside index = at index |> Option.exists (fun who -> who.Location = worlds[index].PartyLocation)
                          // The page that parted them by the log: the first of the run of pages that ends here.
                          let since = seq { number .. -1 .. 0 } |> Seq.takeWhile apart |> Seq.tryLast
                          let origin =
                              match since with
                              | None -> "together"
                              | Some 0 -> "never together"
                              | Some page when not (beside (page - 1)) -> "never together"
                              | Some page when at page |> Option.map _.Location <> (at (page - 1) |> Option.map _.Location) -> "person moved"
                              | Some page when pages[page].Requested |> List.exists _.IsMoveParty -> "party moved by the answer"
                              | Some page when pages[page].Requested |> List.exists (function CreateLocation place -> place.PartyEntersNow | _ -> false) -> "party entered a new place"
                              | Some _ -> "party moved by code"
                          // What the answer wrote for them on the page (its first and its last form).
                          let orders (page: Page) =
                              (page.Requested @ (page.Rejected |> List.map _.Op) @ Option.defaultValue [] page.FirstOps)
                              |> List.choose (function MoveCharacter(who, Place toward) when who = id -> Some toward | _ -> None) |> List.distinct
                          let wrote = orders pages[number] |> String.concat ","
                          let later = [ number + 1 .. min (number + 3) (pages.Length - 1) ]
                          let refused (page: Page) =
                              (page.Rejected @ Option.defaultValue [] page.FirstRejected)
                              |> List.exists (fun refusal -> refusal.Errors |> List.exists (says person.Name) || (string refusal.Op).Contains $"\"{idText}\"")
                          let isRefused = [ number .. min (number + 1) (pages.Length - 1) ] |> List.exists (fun index -> refused pages[index])
                          let isBrought =
                              later |> List.exists (fun index -> pages[index].Events |> List.exists (function CharacterMoved(who, place) -> who = id && place = worlds[index].PartyLocation | _ -> false))
                          let isDoubled =
                              number :: later |> List.exists (fun index -> pages[index].Events |> List.exists (function CharacterCreated other -> other.Id <> id && (says person.Name other.Name || says other.Name person.Name) | _ -> false))
                          let waits =
                              number :: later
                              |> List.exists (fun index ->
                                  let read = List.truncate (index + 1) one.Pages
                                  StoryArc.atParty worlds[index]
                                  |> List.exists (fun beat -> StoryArc.awaited worlds[index] read beat |> List.exists (fun entry -> StoryArc.entityOf entry = Some(Character id))))
                          let named = seq { number .. pages.Length - 1 } |> Seq.takeWhile (fun index -> apart index && says person.Name pages[index].Narration) |> Seq.length
                          let onPage = says person.Name pages[number].Narration
                          let near = [ number - 1 .. min (number + 1) (pages.Length - 1) ] |> List.exists (fun index -> says person.Name pages[index].Narration)
                          String.concat "\t" [ hash; kind; run; $"{one.Scenario}/{one.Seed}"; string number; idText; origin; (if wrote = "" then "-" else wrote); string onPage; string near; string isRefused; string isBrought; string isDoubled; string waits; string named; string (pages[number].Round.IsSome); string (defaultArg since number); string (let bare = Text.RegularExpressions.Regex.Replace(pages[number].Narration, "[\"\u201c][^\"\u201d]*[\"\u201d]", " ") in says person.Name bare); string (says person.Name (pages[number].Beat + " " + pages[number].Summary)) ] ]
File.WriteAllLines(into, lines)
printfn $"{lines.Length} rows"
let outside =
    wanted.Keys |> Seq.map fst |> Seq.distinct |> Seq.length
printfn $"runs {outside}"
