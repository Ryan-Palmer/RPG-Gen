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
                  for o in found do
                      match
                          (try
                              Some (MechanicsScenes.scene o.Scene).Page
                           with _ ->
                               None)
                      with
                      | None -> ()
                      | Some start ->
                          let played = o.Pages |> List.filter (fun p -> p.Number > 0)

                          for i, page in List.indexed played do
                              let e = start :: List.take i played

                              yield
                                  { From = sprintf "SHEET %s %s r%d" (Path.GetFileName folder) o.Id o.Repeat
                                    Page = page
                                    Before = Evolve.ofPages e
                                    Earlier = e }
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
    |> Seq.map (fun t ->
        { From = sprintf "%s %s p%d" t.Run t.Story t.Page.Number
          Page = t.Page
          Before = t.Before
          Earlier = t.Earlier })
    |> Seq.toList

let all = ofSheet @ stories |> List.distinctBy (fun c -> c.Page.Input, c.Page.Beat, c.Page.Number)
let isHero (w: World) who = List.contains who w.Party

let brings (w: World) (ops: Op list) =
    ops
    |> List.sumBy (function
        | ChangeGold(who, g) when g > 0 && isHero w who -> int64 g
        | PayPromise(_, _, g, _) -> int64 g
        | _ -> 0L)

let openQuests (w: World) = w.Quests.Values |> Seq.filter (fun q -> q.Status = Active) |> Seq.toList

let replay c ops =
    let raw: Resolution =
        { Beat = c.Page.Beat
          Time = Moments 6
          Ops = ops
          Reply = None
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    let calm = c.Before.Combat.IsNone

    let a, kept, moved, _ =
        (TermsStep.settle engine c.Earlier c.Before calm [] c.Page.Input raw CancellationToken.None).Result

    let settled, _, _, _ =
        (Settle.settle engine c.Before c.Earlier None false c.Page.Actions c.Page.Input a CancellationToken.None).Result

    let mechanics: Mechanics.Outcome =
        { World = c.Before
          Rolls = c.Page.Rolls
          Events = []
          Attacked = Set.empty
          Rested = false
          Played = c.Page.Actions |> List.map (fun x -> x, c.Page.Rolls) }

    let ctx: Decide.Context =
        { Decide.unchecked (Rng.seeded 7UL) with
            Denials =
                Some
                    { Denials.ofPage c.Before mechanics.Played with
                        Said = c.Page.Input
                        Held = JobVisit.held c.Before c.Earlier
                        Jobs = JobPayment.terms c.Earlier } }

    Resolve.attempt ctx c.Before mechanics c.Earlier c.Page.Actions c.Page.Input settled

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
