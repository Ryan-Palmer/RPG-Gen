// The DM asked about 45 things of eight saved stories, with and without the older pages (docs/design/looks-back.md, marks.md).
// After `dotnet build RPGGen.slnx`, from the checkout's root:
//   dotnet fsi spikes/looks-back/ask.fsx <folder with one story folder per name> <out folder> [--dry]
#load "../refs.fsx"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"
open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let args = fsi.CommandLineArgs |> Array.skip 1
let isDry = args |> Array.contains "--dry"
let root, out = args[0], args[1]
Directory.CreateDirectory out |> ignore

let load name =
    match Store.load (Store.StoriesRoot root) name with
    | Ok story -> story
    | Error error -> failwith $"{name}: {error}"

let stories =
    Directory.GetDirectories root
    |> Array.map (fun folder -> let name = Path.GetFileName folder in name, load name)
    |> Map.ofArray

let text (element: JsonElement) (name: string) =
    match element.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> Some(value.GetString())
    | _ -> None

let questions =
    [ for item in JsonDocument.Parse(File.ReadAllText "spikes/looks-back/questions.json").RootElement.EnumerateArray() do
          let page = match item.TryGetProperty "p" with | true, number -> Some(number.GetInt32()) | _ -> None
          (text item "s").Value, page, (text item "q").Value, text item "a" ]

let passagesOf (story: Store.Story) question = LookBack.passages story.Pages question

/// The request as it was before: the same one without its section of older pages.
let without (prompt: string) =
    match prompt.IndexOf "\nOLDER PAGES THAT BEAR ON" with
    | -1 -> prompt
    | start ->
        let next = [ "\nTHE PLAYER ASKS:" ] |> List.map (fun head -> prompt.IndexOf(head, start + 1)) |> List.filter (fun at -> at > 0) |> List.min
        prompt[.. start - 1] + prompt[next..]

if isDry then
    for index, (name, page, question, answer) in List.indexed questions do
        let story = stories[name]
        let watch = Stopwatch.StartNew()
        let found = passagesOf story question
        let spent = watch.ElapsedMilliseconds
        let prompt = Questions.prompt story question
        let hit = match page with Some page -> (if found |> List.exists (fun passage -> passage.Page = page) then "HIT " else "MISS") | None -> "none"
        printfn "%2d %s %s want %A got %A | %d -> %d letters, %d ms | code alone answers: %b | %s" index hit name page (found |> List.map _.Page) (without prompt).Length prompt.Length spent (Questions.known story question).Rest.IsNone question
else
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
    let dice = Random 45
    let answers =
        [ for turn in 1..2 do
              for index, (name, _, question, answer) in List.indexed questions do
                  let story = stories[name]
                  let prompt = Questions.prompt story question
                  // The old request was asked the first 60 in run 1.
                  for arm, prompt in (if index < 60 then [ "new", prompt ] elif turn = 1 then [ "old", without prompt; "new", prompt ] else [ "new", prompt; "old", without prompt ]) do
                      let watch = Stopwatch.StartNew()
                      let reply = (TableCalls.ask engine (Schema.tableReply (Questions.describedIn story)) prompt CancellationToken.None).Result
                      let said =
                          match reply with
                          | Ok(Schema.Told told) -> told.Answer + (if told.NewFacts.IsEmpty then "" else $" [NEW FACTS {told.NewFacts.Length}]")
                          | Ok(Schema.NeedsCheck check) -> $"ROLL {check.Skill}: {check.Answer}"
                          | Error error -> $"FAILED {error}"
                      {| Index = index; Turn = turn; Arm = arm; Letters = prompt.Length; Seconds = watch.Elapsed.TotalSeconds; Question = question; Right = answer; Said = said |} ]
    let shuffled = answers |> List.sortBy (fun _ -> dice.Next())
    File.WriteAllText(Path.Combine(out, "key.json"), JsonSerializer.Serialize shuffled)
    let lines =
        [ for index, _ in List.indexed questions do
              let mine = shuffled |> List.indexed |> List.filter (fun (_, one) -> one.Index = index)
              let _, first = mine.Head
              let right = first.Right |> Option.defaultValue "NEVER TOLD"
              $"## {index} {first.Question}  <<{right}>>"
              for at, one in mine do
                  $"{at}: {one.Said}" ]
    File.WriteAllLines(Path.Combine(out, "shuffled.txt"), lines)
    for arm in [ "old"; "new" ] do
        let mine = answers |> List.filter (fun one -> one.Arm = arm)
        let seconds = mine |> List.map _.Seconds |> List.sort
        printfn "%s: letters mean %.0f max %d; seconds median %.2f, slowest %.2f" arm (mine |> List.averageBy (fun one -> float one.Letters)) (mine |> List.map _.Letters |> List.max) seconds[seconds.Length / 2] (List.last seconds)
