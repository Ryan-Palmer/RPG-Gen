// #551: a place for an event by code, tried on every different event of the saved plans. No model. Writes .run/551/words.jsonl.
//   1 words: the first place of the plan or the world that the event's own words put it in, at or near
//   2 holder: where a person, creature or thing that it needs stands
//   3 other: the place of another event of the act that needs the same person or thing
// dotnet fsi spikes/act-places-551/words.fsx
#load "../refs.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let bare (name: string) = if name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) then name.Substring 4 else name

/// The clauses that tell the event: those after a comma that begin with what somebody does meanwhile, or what a thing holds, are left out.
let clauses (what: string) =
    match what.Split([| ", "; "; "; ". " |], StringSplitOptions.RemoveEmptyEntries) |> List.ofArray with
    | [] -> []
    | first :: rest -> first :: (rest |> List.filter (fun clause -> not (Regex.IsMatch(clause, @"^(\w+ing|its|their|his|her|which|who|whose|where|while|as|despite|even)\b", RegexOptions.IgnoreCase))))

/// "of" only after a part of a place ("the edge of"), and not where something goes or points: "the crest of the Customs House", "toward the edge of".
let inIt = @"(\b(in|at|near|inside|within|on|upon|outside|beneath|below|under|above|behind|beside|by|around|along|across|through|throughout|before|against)\s+(the\s+)?|(?<!\b(toward|towards|to|into)\s+(the\s+)?(\w+\s+)?)\b(edge|mouth|shadows?|steps|centre|center|middle|floor|walls?|depths|entrance|threshold|alley|corner|heart|base|foot|doors?|top|bottom|side|alcove|gloom|ruins)\s+of\s+(the\s+)?)"

/// The place that the words name as where it is: the first after a word such as "in" or "near", or the one that begins a clause.
let byWords (places: string list) (what: string) : string option =
    clauses what
    |> List.collect (fun clause ->
        places
        |> List.choose (fun place ->
            let name = Regex.Escape(bare place)
            let found = Regex.Match(clause, inIt + name + @"\b(?!')", RegexOptions.IgnoreCase)
            let subject = Regex.Match(clause, @"^(the\s+)?" + name + @"\b(?!')", RegexOptions.IgnoreCase)
            if subject.Success then Some(0, -name.Length, place) elif found.Success then Some(found.Index + 1, -name.Length, place) else None)
        |> List.sort |> List.truncate 1)
    |> List.tryHead |> Option.map (fun (_, _, place) -> place)

let rows =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName run
          let file = Path.Combine(run, "pages.jsonl")
          if name >= "20261217" && name < "20261227-2330" && File.Exists file then
              let found = try (match Images.readSet file with Ok found -> found |> List.map (fun (a, b, pages) -> a, b, List.ofSeq pages) | Error _ -> []) with _ -> []
              for scenario, seed, pages in found do
                  for page, world in List.zip pages (Pacing.worldsOf pages) do
                      for event in Evolve.pageEvents page do
                          match event, world.Arc with
                          | ActDetailed(number, beats, _), Some arc ->
                              let nameOf id = world.Locations.TryFind id |> Option.map _.Name
                              let places = [ yield! world.Locations.Values |> Seq.map _.Name; yield! arc.Cast |> List.filter (fun entry -> entry.Kind = CastPlace) |> List.map _.Name ] |> List.distinctBy (bare >> _.ToLowerInvariant())
                              let rec holderOf (entity: EntityRef) depth =
                                  match entity with
                                  | EntityRef.Character id when List.contains id world.Party -> None
                                  | EntityRef.Character id -> World.tryCharacter id world |> Option.bind (fun who -> nameOf who.Location)
                                  | EntityRef.Item id ->
                                      match world.Items.TryFind id |> Option.map _.Holder with
                                      | Some(InLocation place) -> nameOf place
                                      | Some(HeldBy who) when depth < 5 -> holderOf (EntityRef.Character who) (depth + 1)
                                      | Some(InContainer other) when depth < 5 -> holderOf (EntityRef.Item other) (depth + 1)
                                      | _ -> None
                                  | EntityRef.Location _ -> None
                              for beat in beats do
                                  let others = beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.filter (fun entry -> entry.Kind <> CastPlace)
                                  {| Run = name; Act = number; Turn = beat.Turn; What = beat.What; Story = arc.Throughline
                                     Plan = StoryArc.placeNeed arc.Cast beat |> Option.map _.Name |> Option.toObj
                                     Here = nameOf world.PartyLocation |> Option.toObj
                                     Places = places
                                     Words = byWords places beat.What |> Option.toObj
                                     Holder = others |> List.tryPick (fun entry -> entry.Bound |> Option.bind (fun (entity, _) -> holderOf entity 0)) |> Option.toObj
                                     Other =
                                        beats
                                        |> List.filter (fun other -> other.Key <> beat.Key && other.Needs |> List.exists (fun need -> others |> List.exists (fun entry -> entry.Key = need)))
                                        |> List.tryPick (StoryArc.placeNeed arc.Cast) |> Option.map _.Name |> Option.toObj |}
                          | _ -> () ]
    |> List.distinctBy _.What

File.WriteAllLines(".run/551/words.jsonl", [ for row in rows -> Text.Json.JsonSerializer.Serialize row ])
let has (text: string) = not (isNull text)
let same (one: string) (other: string) = has one && has other && bare(one).ToLowerInvariant() = bare(other).ToLowerInvariant()
for name, some in [ "with a place in the plan", rows |> List.filter (fun row -> has row.Plan); "with none", rows |> List.filter (fun row -> not (has row.Plan)) ] do
    printfn "%s: %d different events" name some.Length
    let words = some |> List.filter (fun row -> has row.Words)
    let holder = some |> List.filter (fun row -> not (has row.Words) && has row.Holder)
    let other = some |> List.filter (fun row -> not (has row.Words) && not (has row.Holder) && has row.Other)
    printfn "  by words %d, as the plan %d | then by holder %d, as the plan %d | then by another event %d, as the plan %d | left %d (plan says here: %d)"
        words.Length (words |> List.filter (fun row -> same row.Words row.Plan) |> List.length) holder.Length (holder |> List.filter (fun row -> same row.Holder row.Plan) |> List.length)
        other.Length (other |> List.filter (fun row -> same row.Other row.Plan) |> List.length)
        (some.Length - words.Length - holder.Length - other.Length)
        (some |> List.filter (fun row -> not (has row.Words) && not (has row.Holder) && not (has row.Other) && same row.Here row.Plan) |> List.length)
let shown = rows |> List.filter (fun row -> has row.Plan && has row.Words && not (same row.Words row.Plan)) |> List.sortBy (fun row -> hash row.What) |> List.truncate 30
for row in shown do printfn "PLAN %s | WORDS %s | %s" row.Plan row.Words row.What
