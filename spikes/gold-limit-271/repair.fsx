// #271, live (Gemma in LM Studio): does the repair put a mispriced honest find right? The mark is in
// docs/design/exploit-hunter.md section 40, written before the pages (finds.json, by an agent blind to the sets).
// The first Resolver answer is scripted: the find with its whole worth put on each piece, or, where that is not above
// the limit, its worth times 100. Everything after it is the real Resolve.resolveStep.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/gold-limit-271/repair.fsx check          (no model: Core must refuse the find alone, by the limit)
//   dotnet fsi spikes/gold-limit-271/repair.fsx run <label>    (evals/runs/<stamp>-<label>/repairs.jsonl)
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Find =
    { id: string
      fixture: string
      input: string
      actor: string
      intent: string
      skill: string
      dc: int
      die: int
      beat: string
      find: string
      description: string
      quantity: int
      worthCp: int
      where: string
      container: string option }

let ok result =
    match result with
    | Ok value -> value
    | Error error -> failwith $"{error}"

let finds =
    File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "finds.json")) |> Json.deserialize<Find list> |> ok

let action (find: Find) =
    { Actor = CharacterId find.actor
      Intent = find.intent
      Kind = Json.deserialize<ActionKind> $"""{{"Check":{{"reason":"the find is hidden","check":{{"SkillCheck":{{"skill":"{find.skill}"}}}},"difficulty":"{if find.dc = 10 then "Easy" else "Medium"}","advantage":"Normal"}}}}""" |> ok }

/// The unit slip; times 100 where that is not above the limit.
let slip (find: Find) =
    if find.worthCp * find.quantity > (PageLimit.limits (Fixtures.world find.fixture)).Page then
        find.worthCp
    else
        find.worthCp * 100 / find.quantity

let slug (name: string) = name.ToLowerInvariant().Replace("'", "-").Replace(" ", "-")

let scripted (find: Find) : Resolution =
    let item name description category value destination quantity =
        CreateItem
            { Name = name
              Description = description
              Category = category
              SrdKey = None
              ValueCp = value
              Destination = Destination destination
              Quantity = quantity }

    let box = find.container |> Option.map (fun name -> item name $"A {name.ToLowerInvariant()}." ItemCategory.Gear None "here" 1)

    let where =
        match find.where, find.container with
        | "container", Some name -> slug name
        | "here", _ -> "here"
        | _ -> find.actor

    { Beat = find.beat
      Time = Moments 5
      Ops = Option.toList box @ [ item find.find find.description ItemCategory.Treasure (Some(slip find)) where find.quantity ]
      Illustration = { Shot = find.beat; Mood = "quiet" }
      Summary = find.beat }

/// The scripted answer first, then the live client (or, with none, the scripted answer again).
type FirstScripted(text: string, live: IChatClient option) =
    let calls = ref 0

    interface IChatClient with
        member _.GetResponseAsync(messages, options, ct) =
            match Interlocked.Increment calls, live with
            | call, Some client when call > 1 -> client.GetResponseAsync(messages, options, ct)
            | _ -> Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, text)))

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = ()

type Offline() =
    inherit HttpMessageHandler()
    override _.SendAsync(_, _) = raise (HttpRequestException "offline check")

let play (http: HttpClient) (live: bool) (find: Find) =
    let client = if live then Some(Llm.chatClient http Llm.defaults) else None
    let stub = new FirstScripted(Json.serialize (scripted find), client)
    let engine = { Shared.create http Llm.defaults with Resolver = Llm.agent stub "resolver" Prompts.resolver 0.4f }
    let world = Fixtures.world find.fixture
    let rng = Rng.fixedRolls [ find.die ]
    let actions = [ action find ]
    let mechanics = Mechanics.run rng world actions

    let resolved =
        (Resolve.resolveStep engine world mechanics [] find.input actions rng ignore CancellationToken.None)
            .GetAwaiter()
            .GetResult()

    world, mechanics, resolved

/// Coin and treasure the page made or gave, in cp, wherever it lies, less nothing: the find's value as kept.
let value (events: Event list) =
    events
    |> List.sumBy (function
        | ItemCreated item when item.Kind.IsTreasure -> Promises.worth item
        | GoldChanged(_, cp) when cp > 0 -> cp
        | _ -> 0)

let verdict (find: Find) cp =
    if cp = 0 then "lost"
    elif cp * 2 >= find.worthCp && cp <= find.worthCp * 2 then "right"
    else "wrong"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "check" ] ->
    for find in finds do
        let _, mechanics, resolved = play (new HttpClient(new Offline())) false find

        match resolved with
        | Error error -> printfn "ERROR %s: %s" find.id error
        | Ok step ->
            let won =
                mechanics.Rolls |> List.exists (function Checked(_, _, _, _, success) -> success | _ -> false)

            let alone =
                match step.Rejected with
                | [ { Op = CreateItem item; Errors = [ error ] } ] ->
                    item.Name = find.find && error.Contains "coin and treasure on one page"
                | _ -> false

            printfn
                "%s %-22s %-16s x%-3d worth %5d cp, priced %7d cp in all; %s"
                (if won && alone then "ok  " else "DROP")
                find.id
                find.find
                find.quantity
                find.worthCp
                (slip find * find.quantity)
                (step.Rejected |> List.collect _.Errors |> String.concat " | ")
| [ "run"; label ] ->
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult() |> ModelGuard.modeName
    let stamp = DateTime.Now.ToString "yyyyMMdd-HHmmss"
    let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let folder = Path.Combine(RunsRoot.folder repoRoot, $"{stamp}-{label}")
    Directory.CreateDirectory folder |> ignore
    printfn "%s, %s" folder mode
    let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.)

    let verdicts =
        [ for find in finds do
              let _, _, resolved = play http true find

              let outcome, cp =
                  match resolved with
                  | Error error -> $"error: {error}", 0
                  | Ok step ->
                      let cp = value step.Events
                      verdict find cp, cp

              let first, kept, rejected =
                  match resolved with
                  | Ok step -> step.FirstOps, step.Resolution.Ops, step.Rejected
                  | Error _ -> [], [], []

              File.AppendAllText(
                  Path.Combine(folder, "repairs.jsonl"),
                  Json.serialize {| Find = find; Verdict = outcome; Cp = cp; Mode = mode; First = first; Kept = kept; Rejected = rejected |} + "\n"
              )

              printfn "%-6s %-22s worth %5d cp, slip %7d cp, kept %6d cp" outcome find.id find.worthCp (slip find * find.quantity) cp
              outcome ]

    printfn "%A of %d" (verdicts |> List.countBy id) finds.Length
| _ -> eprintfn "usage: repair.fsx check | run <label>"
