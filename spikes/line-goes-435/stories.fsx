// #435: marks a to d of the stories (docs/design/where-the-line-goes.md sections 11 and 13). No model.
//   dotnet fsi spikes/line-goes-435/stories.fsx draw <folder> <old run>,<old run>... <new run>,...   lines.txt for two blind labellers, key.jsonl
//   dotnet fsi spikes/line-goes-435/stories.fsx count <folder>                                       with a.txt and b.txt: "<id> party|one|no"
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Prompts
open RPGGen.Eval

type Line =
    { Id: string
      Group: string
      Story: string
      Page: int
      Moved: bool
      Asked: bool
      Sent: bool
      BySide: bool // the older move question moved them (#182)
      Made: bool // code made the move
      LostRoll: bool
      Fight: bool
      NewPlaces: int
      Input: string }

let args = fsi.CommandLineArgs |> Array.tail
let folder = Directory.CreateDirectory(args[1]).FullName
let runs = "I:/Repos/RPGGen/evals/runs/"
let named (list: string) = list.Split ',' |> Array.toList |> List.map (fun run -> runs + run)

let linesOf group run =
    [ for story in StoryJudge.readStories run |> Result.defaultWith failwith do
          let worlds =
              story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for index, page in List.indexed story.Pages do
              if page.Number > 0 then
                  let has name = page.Timings |> Map.tryFind name |> Option.exists (fun count -> count > 0.)

                  { Id = ""
                    Group = group
                    Story = $"{story.Scenario}/{story.Seed}"
                    Page = page.Number
                    Moved = worlds[index].PartyLocation <> worlds[index + 1].PartyLocation
                    Asked = has "leaveasked"
                    Sent = has "leavesent"
                    BySide = has "movemade"
                    Made = has "pressmoved" || has "leavemade"
                    LostRoll =
                      page.Rolls
                      |> List.exists (function
                          | Checked(who, _, _, _, isWon) -> not isWon && List.contains who worlds[index].Party
                          | _ -> false)
                    Fight = page.Round.IsSome
                    NewPlaces = page.Events |> List.filter _.IsLocationCreated |> List.length
                    Input = page.Input } ]

if args[0] = "draw" then
    let lines =
        (named args[2] |> List.collect (linesOf "Old")) @ (named args[3] |> List.collect (linesOf "New"))
        |> List.randomShuffleWith (Random 4353)
        |> List.mapi (fun index line -> { line with Id = $"S{index + 1:D3}" })

    File.WriteAllLines($"{folder}/key.jsonl", lines |> List.map Json.serialize)
    File.WriteAllLines($"{folder}/lines.txt", lines |> List.map (fun line -> line.Id + "\t" + line.Input.ReplaceLineEndings " "))
    printfn "%d lines" lines.Length
else
    let key = Jsonl.read<Line> $"{folder}/key.jsonl" |> Result.defaultWith failwith

    let labels name =
        File.ReadAllLines $"{folder}/{name}"
        |> Array.map (fun line -> line.Split([| ' '; '\t' |], StringSplitOptions.RemoveEmptyEntries))
        |> Array.filter (fun parts -> parts.Length = 2)
        |> Array.map (fun parts -> parts[0], parts[1])
        |> Map.ofArray

    let a, b = labels "a.txt", labels "b.txt"
    let many test lines = lines |> List.filter test |> List.length
    let isParty line = a[line.Id] = "party" && b[line.Id] = "party"
    let isStaying line = a[line.Id] <> "party" && b[line.Id] <> "party"
    printfn "the labellers agree on %d of %d" (key |> many (fun line -> a[line.Id] = b[line.Id])) key.Length

    for group, ofGroup in key |> List.groupBy _.Group do
        for story, lines in (group, ofGroup) :: (ofGroup |> List.groupBy _.Story |> List.sortBy fst) do
            let goes, stays = List.filter isParty lines, List.filter isStaying lines

            printfn
                "%s %s: %d lines; go %d, moved %d; stay %d, moved %d; in doubt %d, moved %d; place changes %d; new places %d; asked %d, sent %d (stay: %d), code-made %d"
                group story lines.Length goes.Length (goes |> many _.Moved) stays.Length (stays |> many _.Moved)
                (lines.Length - goes.Length - stays.Length) (lines |> many (fun line -> line.Moved && not (isParty line) && not (isStaying line)))
                (lines |> many _.Moved) (lines |> List.sumBy _.NewPlaces) (lines |> many _.Asked) (lines |> many _.Sent)
                (stays |> many (fun line -> line.Sent && line.Moved)) (lines |> many _.Made)

    let side group = key |> List.filter (fun line -> line.Group = group)
    let old, now = side "Old", side "New"
    let share lines = let goes = List.filter isParty lines in 100. * float (goes |> many _.Moved) / float (max 1 goes.Length)
    let wrong lines = lines |> many (fun line -> line.Moved && isStaying line)
    let sent = now |> List.filter (fun line -> line.Moved && (line.Sent || line.BySide) && not (isParty line))
    let rate lines = 100. * float (wrong lines) / float (List.length lines)
    let places lines = lines |> List.sumBy _.NewPlaces
    let goes = now |> many isParty
    let verdict isMet = if isMet then "met" else "MISSED"
    printfn "\na) lines that go, moved: %.0f%% of %d, old %.0f%%: %s" (share now) goes (share old) (verdict (goes >= 10 && share now >= 50. && share now >= share old + 25.))
    printfn "b) sent by the question or code, on a line that one labeller or both do not call party: %d: %s" sent.Length (verdict (sent.Length <= 1))
    printfn "c) wrong moves: %d (%.2f in 100 pages), old %d (%.2f): %s" (wrong now) (rate now) (wrong old) (rate old) (verdict (rate now <= rate old + 1.))
    printfn "d) new places: %d, old %d: %s" (places now) (places old) (verdict (places now <= 2 * places old))

    printfn "\nGo and not moved, moved and not gone, sent (N = new stories):"

    for line in key |> List.sortBy (fun line -> line.Group, line.Story, line.Page) do
        if isParty line <> line.Moved || line.Sent then
            printfn
                "%s %s p%d %s/%s moved=%b asked=%b sent=%b made=%b lost=%b fight=%b: %s"
                line.Group line.Story line.Page a[line.Id] b[line.Id] line.Moved line.Asked line.Sent line.Made line.LostRoll line.Fight line.Input
