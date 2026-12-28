// Plans without steps and pace (#561, docs/design/plan-steps.md): the story's plan for each written world, with the
// tokens of its first call. It loads the build of its own checkout, so today's arms run from a checkout of v2 with this
// folder copied in. Clues are left out: they come after the events and no reader sees them. Needs Gemma.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/plan-steps/plans.fsx <arm> <from> <to> <out.jsonl>
#load "../refs.fsx"
#load "../act-journey/openings.fsx"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open Openings

let private args = fsi.CommandLineArgs |> Array.skip 1
let private spikes = Path.Combine(__SOURCE_DIRECTORY__, "..")

let private read (file: string) =
    [ for world in JsonDocument.Parse(File.ReadAllText(Path.Combine(spikes, file))).RootElement.EnumerateArray() ->
          written world ]

/// 29 worlds: the 15 reserve worlds of act-journey in draw order, then #469's two sets of seven.
let private worlds =
    let all = read "act-journey/shut/worlds.json" |> Map.ofList

    [ for line in File.ReadAllLines(Path.Combine(spikes, "act-journey/shut/draw.tsv")) do
          match line.Split '\t' with
          | [| id; "reserve" |] -> yield id, all[id]
          | _ -> () ]
    @ read "event-place-469/worlds-k.json"
    @ read "event-place-469/worlds-l.json"

/// The output tokens of each reply, in order, read from the reply itself.
type private Counting(tokens: Collections.Concurrent.ConcurrentQueue<int>) =
    inherit DelegatingHandler(new HttpClientHandler())

    member private _.Pass(request: HttpRequestMessage, ct: CancellationToken) = base.SendAsync(request, ct)

    override this.SendAsync(request, ct) =
        task {
            let! response = this.Pass(request, ct)
            do! response.Content.LoadIntoBufferAsync ct
            let! body = response.Content.ReadAsStringAsync ct

            Regex.Matches(body, "\"completion_tokens\"\\s*:\\s*(\\d+)")
            |> Seq.tryLast
            |> Option.iter (fun found -> tokens.Enqueue(int found.Groups[1].Value))

            return response
        }

let private plan (arm: string) (id: string) (spec: Setup.OpeningSpec) =
    task {
        let tokens = Collections.Concurrent.ConcurrentQueue<int>()
        let client = new HttpClient(new Counting(tokens), Timeout = TimeSpan.FromMinutes 5.0)
        let engine = Shared.create client Llm.defaults

        let world =
            match Setup.opening spec with
            | Ok events -> Evolve.fold Evolve.empty events
            | Error problems -> failwithf "%A" problems

        let spines = Collections.Concurrent.ConcurrentQueue<{| Tokens: int; Seconds: float |}>()

        let writer =
            let today = ArcStep.writer engine

            { today with
                Spine =
                    fun prompt ct ->
                        task {
                            let clock = Stopwatch.StartNew()
                            let! made = today.Spine prompt ct

                            spines.Enqueue
                                {| Tokens = Seq.tryLast tokens |> Option.defaultValue 0
                                   Seconds = clock.Elapsed.TotalSeconds |}

                            return made
                        }
                Routes =
                    fun keys _ _ _ ->
                        let clue: ArcDraft.Route =
                            { Text = "A letter speaks of it."
                              Via = "anywhere" }

                        let made: ArcDraft.Routes =
                            { Beats = [ for key in keys -> { Beat = key; Routes = List.replicate 3 clue } ] }

                        Task.FromResult(Ok made) }

        let! drafted = ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None

        // A second spine is code's refusal of the first (P4).
        printfn "%s %s: plan calls %A" arm id (List.ofSeq spines)

        match drafted with
        | Error error -> return Json.serialize {| Arm = arm; World = id; Failed = error; Spines = List.ofSeq spines |}
        | Ok(made, problem) ->
            let arc = (Evolve.fold world made).Arc.Value

            let castName (key: CastKey) =
                StoryArc.tryCast key arc |> Option.map _.Name |> Option.defaultValue "nobody"

            let events =
                (StoryArc.beatsOf 1 arc |> List.sortBy _.Turn)
                @ (arc.Beats |> List.filter (fun beat -> beat.Turn && beat.Act > 1))

            return
                Json.serialize
                    {| Arm = arm
                       World = id
                       Failed = ""
                       Problem = Option.defaultValue "" problem
                       Spines = List.ofSeq spines
                       Title = spec.Bible.Title
                       Start = world.Locations[world.PartyLocation].Name
                       StartText = spec.StartDescription
                       Arc = arc
                       Throughline = arc.Throughline
                       Situation = arc.Opening.Situation
                       Present = arc.Opening.Present |> List.map castName
                       Question = arc.Acts.Head.Question
                       Ending = arc.Ending
                       Cast =
                        [ for entry in arc.Cast ->
                              {| Name = entry.Name
                                 Kind = string entry.Kind
                                 Role = entry.Role
                                 Pronouns = entry.Pronouns |> Option.map string |> Option.defaultValue "" |} ]
                       Events =
                        [ for beat in events ->
                              {| Act = beat.Act
                                 Turn = beat.Turn
                                 What = beat.What |} ]
                       Fronts =
                        [ for act in arc.Acts ->
                              {| Name = act.Front.Name
                                 Owner = act.Front.Owner |> Option.map castName |> Option.defaultValue "nobody"
                                 Wants = act.Front.Wants |} ] |}
    }

let private run () =
    for id, spec in worlds[int args[1] .. int args[2] - 1] do
        File.AppendAllText(args[3], (plan args[0] id spec).Result + "\n")

printfn "%d worlds" worlds.Length
run ()
