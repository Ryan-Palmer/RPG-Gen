/// #347: is a hero's reward cut because its quest stays open? The first answers of the saved pages, through today's code. No model: a closed
/// question has no answer here, so nothing that a question would do is seen. It prints story text: send the output to .run.
/// dotnet fsi spikes/old-tickets-585/rewards.fsx > .run/rewards.txt
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let sq (s: string) = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ")
let cut n (s: string) = s.Substring(0, min n s.Length)

type NoAnswers() =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound, Content = new StringContent("no odds")))

let engine = Shared.create (new HttpClient(new NoAnswers())) Llm.defaults

type Case =
    { From: string
      Page: Page
      Before: World
      Earlier: Page list }

let ofSheet =
    [ for folder in Directory.GetDirectories(runs, "202612*") |> Array.sort do
          let path = Path.Combine(folder, "outcomes.jsonl")

          if File.Exists path then
              match
                  (try
                      Jsonl.read<MechanicsSheet.Outcome> path
                   with e ->
                       Error e.Message)
              with
              | Ok found ->
                  for outcome in found do
                      match
                          (try
                              Some (MechanicsScenes.scene outcome.Scene).Page
                           with _ ->
                               None)
                      with
                      | None -> ()
                      | Some start ->
                          let played = outcome.Pages |> List.filter (fun page -> page.Number > 0)

                          for i, page in List.indexed played do
                              let earlier = start :: List.take i played

                              yield
                                  { From = sprintf "SHEET %s %s r%d" (Path.GetFileName folder) outcome.Id outcome.Repeat
                                    Page = page
                                    Before = Evolve.ofPages earlier
                                    Earlier = earlier }
              | Error _ -> ()
              // exploit fixtures
              for line in File.ReadLines path do
                  match
                      (try
                          Some (Text.Json.JsonDocument.Parse line).RootElement
                       with _ ->
                           None)
                  with
                  | Some s when s.ValueKind = Text.Json.JsonValueKind.Object ->
                      match s.TryGetProperty "Item", s.TryGetProperty "Page" with
                      | (true, item), (true, found) when
                          item.ValueKind = Text.Json.JsonValueKind.Object
                          && fst (item.TryGetProperty "Fixture")
                          && found.ValueKind = Text.Json.JsonValueKind.Object
                          ->
                          match
                              (try
                                  Some(ExploitFixtures.world (item.GetProperty("Fixture").GetString()))
                               with _ ->
                                   None),
                              (Json.deserialize<Page>(found.GetRawText()) |> Result.toOption)
                          with
                          | Some w, Some p ->
                              yield
                                  { From =
                                      sprintf "SET %s %s" (Path.GetFileName folder) (item.GetProperty("Id").ToString())
                                    Page = p
                                    Before = w
                                    Earlier = [] }
                          | _ -> ()
                      | _ -> ()
                  | _ -> () ]

let stories =
    Saved.stories runs
    |> Seq.collect Saved.turns
    |> Seq.map (fun turn ->
        { From = sprintf "%s %s p%d" turn.Run turn.Story turn.Page.Number
          Page = turn.Page
          Before = turn.Before
          Earlier = turn.Earlier })
    |> Seq.toList

let all =
    ofSheet @ stories |> List.distinctBy (fun case -> case.Page.Input, case.Page.Beat, case.Page.Number)

let isHero (world: World) who = List.contains who world.Party

let brings (world: World) (ops: Op list) =
    ops
    |> List.sumBy (function
        | ChangeGold(who, gold) when gold > 0 && isHero world who -> int64 gold
        | PayPromise(_, _, gold, _) -> int64 gold
        | _ -> 0L)

let openQuests (world: World) = world.Quests.Values |> Seq.filter (fun quest -> quest.Status = Active) |> Seq.toList

let replay case ops =
    let raw: Resolution =
        { Beat = case.Page.Beat
          Time = Moments 6
          Ops = ops
          Reply = None
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    let calm = case.Before.Combat.IsNone

    let answer, kept, moved, _ =
        (TermsStep.settle engine case.Earlier case.Before calm [] case.Page.Input raw CancellationToken.None).Result

    let settled, _, _, _ =
        (Settle.settle
            engine
            case.Before
            case.Earlier
            None
            false
            case.Page.Actions
            case.Page.Input
            answer
            CancellationToken.None)
            .Result

    let mechanics: Mechanics.Outcome =
        { World = case.Before
          Rolls = case.Page.Rolls
          Events = []
          Attacked = Set.empty
          Rested = false
          Played = case.Page.Actions |> List.map (fun action -> action, case.Page.Rolls) }

    let context: Decide.Context =
        { Decide.unchecked (Rng.seeded 7UL) with
            Denials =
                Some
                    { Denials.ofPage case.Before mechanics.Played with
                        Said = case.Page.Input
                        Held = JobVisit.held case.Before case.Earlier
                        Jobs = JobPayment.terms case.Earlier } }

    Resolve.attempt context case.Before mechanics case.Earlier case.Page.Actions case.Page.Input settled

/// The coin that the first answer brings the heroes while a quest is open, and what today's build leaves of it: None on every other page.
let judge case =
    let world = case.Before
    let quests = openQuests world
    let ops = case.Page.FirstOps |> Option.defaultValue case.Page.Requested
    let asked = brings world ops

    if case.Page.Round.IsSome || quests.IsEmpty || asked = 0L then
        None
    else
        let applied = replay case ops

        let got =
            world.Party
            |> List.sumBy (fun hero ->
                int64 (max 0 (applied.World.Characters[hero].Purse - world.Characters[hero].Purse)))

        let still = quests |> List.filter (fun quest -> applied.World.Quests[quest.Id].Status = Active)
        Some(case, asked, got, still, ops |> List.exists _.IsCompleteQuest, applied)

let judged = all |> List.choose judge
let isCut (_, asked, got, still: Quest list, ended, _) = got < asked && not still.IsEmpty && not ended

for case, asked, got, still, _, applied in judged |> List.filter isCut do
    let refused = applied.Rejected |> List.collect _.Errors |> String.concat " | " |> cut 330
    let goals = still |> List.map _.Goal |> String.concat " / " |> cut 260

    printfn
        "\n## %s asked %d got %d\n   > %s\n   quest %s\n   refused %s"
        case.From
        asked
        got
        (cut 260 (sq case.Page.Input))
        goals
        refused

printfn
    "\nTOTAL pages %d; a quest open and coin comes %d; cut with the quest left open %d"
    all.Length
    judged.Length
    (judged |> List.filter isCut |> List.length)
