// #469: can a closed question on the world and start alone, asked before the plan, tell that the party is shut in?
// docs/design/act-journey.md section 12. dotnet build RPGGen.slnx, then:
// dotnet fsi spikes/act-journey/shut/shut.fsx <tune|gate> <variant,...>   (needs Gemma)
#load "../../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private args = fsi.CommandLineArgs |> Array.skip 1
let private here (name: string) = Path.Combine(__SOURCE_DIRECTORY__, name)

let private rows (name: string) =
    [ for line in File.ReadAllLines(here name) do
          if line.Trim() <> "" then
              let parts = line.Trim().Split '\t'
              parts[0], parts[1] ]

/// What the labellers saw, and no more.
let private about =
    dict
        [ for world in JsonDocument.Parse(File.ReadAllText(here "worlds.json")).RootElement.EnumerateArray() do
              let said (name: string) =
                  world.GetProperty(name).GetString() |> Option.ofObj |> Option.defaultValue ""

              yield
                  said "Id",
                  [ $"""Genre: {said "Genre"}. Tone: {said "Tone"}"""
                    $"""Magic: {said "Magic"}"""
                    $"""Never: {said "Limits"}"""
                    $"""The story begins at {said "StartName"}. {said "StartDescription"}"""
                    $"""Weather: {said "Weather"}, hour {world.GetProperty("Hour").GetInt32()}.""" ] ]

/// (the lines to ask, whether YES means shut in)
let private variants =
    Map
        [ "journey",
          (false, [ "Can the party set out on a journey today if it chooses to? Judge the start as it is described, not what may happen later." ])
          "leave",
          (false,
           [ "Can the party leave this place today and travel somewhere else, if it chooses to?"
             "NO if something holds it there now: walls or a locked door, a vessel on its way, weather, a ban, a guard, or no way across." ])
          "shut",
          (true,
           [ "Is the party shut in today: held where it is, so that it cannot set out on a journey even if it chooses to?"
             "Judge the start as it is described, not what may happen later." ])
          "walk",
          (false,
           [ "If the party simply wanted to walk away from this place right now, could they?"
             "YES unless something physically holds them: locked or barred doors, water or a long drop all round, a vessel already under way, or guards who will not let them pass. A trouble that they might stay to solve does not hold them." ])
          "held",
          (true,
           [ "Is something physically holding the party at this place right now: locked or barred doors, water or a long drop all round, a vessel already under way, or guards who will not let them pass?"
             "A trouble that they might stay to solve does not hold them." ])
          "out",
          (false,
           [ "Is there an open way out of this place that the party can take today, on foot, on a mount or by a boat that they can use?" ]) ]

let private rule = "Answer the question about where a story begins."

let private labels =
    let first = dict (rows "labelE.tsv")
    let second = dict (rows "labelF.tsv")

    [ for id, part in rows "draw.tsv" do
          if first[id] = second[id] then
              id, part, (first[id] = "shut") ]

let private shutCount part =
    labels |> List.filter (fun (_, at, shut) -> at = part && shut) |> List.length

/// The set asked: the tuning 20, or the gate 40, topped up from the reserve in seed order until it holds 10 shut in.
let private asked =
    match args[0] with
    | "gate" ->
        let gate = labels |> List.filter (fun (_, part, _) -> part = "gate")

        labels
        |> List.filter (fun (_, part, _) -> part = "reserve")
        |> List.fold
            (fun (set: (string * string * bool) list) world ->
                if set |> List.filter (fun (_, _, shut) -> shut) |> List.length >= 10 then set else set @ [ world ])
            gate
    | part -> labels |> List.filter (fun (_, at, _) -> at = part)

let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private writer = ArcStep.writer (Shared.create http Llm.defaults)

printfn "%s: %d worlds, %d shut in (tune had %d)" args[0] asked.Length (asked |> List.filter (fun (_, _, shut) -> shut) |> List.length) (shutCount "tune")

for name in args[1].Split ',' do
    let yesMeansShut, lines = variants[name]

    let answers =
        [ for id, _, shut in asked do
              let question (order: string list) =
                  String.concat "\n" (about[id] @ lines @ [ $"""Answer with one word: {String.Join(" or ", order)}.""" ])

              let odds =
                  (writer.Odds "shutin" rule question CancellationToken.None).GetAwaiter().GetResult()

              let yes =
                  odds
                  |> List.map (
                      Option.bind (fun (said: Map<string, float>) ->
                          if said.IsEmpty then None
                          else Some((said |> Map.toList |> List.maxBy snd |> fst) = "YES"))
                  )

              // Free only if both orders say so: a split or no answer is shut in.
              let free = not yes.IsEmpty && yes |> List.forall (fun said -> said = Some(not yesMeansShut))
              id, shut, not free, List.exists Option.isNone yes, odds ]

    let count test = answers |> List.filter test |> List.length
    let shut = count (fun (_, shut, _, _, _) -> shut)
    let free = answers.Length - shut
    let missed = count (fun (_, shut, said, _, _) -> shut && not said)
    let found = count (fun (_, shut, said, _, _) -> not shut && not said)

    printfn
        "%s: shut in called free %d of %d (at most %d); free found %d of %d (at least %d); no answer %d"
        name
        missed
        shut
        (shut / 10)
        found
        free
        ((4 * free + 4) / 5)
        (count (fun (_, _, _, silent, _) -> silent))

    for id, shut, said, _, odds in answers do
        if shut <> said then
            printfn "  %s: is %s, odds %A" id (if shut then "shut in" else "free") odds
