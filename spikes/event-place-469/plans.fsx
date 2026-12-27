// Events that have places (#469, docs/design/event-place.md): plans only, no page. Arm T is today's plan, arm F the plan
// with a place chosen for every event and a clue laid at an earlier place, arm J places written first, arm K the ending given a last place of its own. Needs Gemma.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-place-469/plans.fsx <T|F|J|K|L> <set> <from> <to> <out.jsonl>
// <set>: `tune` (spikes/act-journey/play-worlds.json) or `run` (the reserve worlds of act-journey/shut, in draw order;
// the first 8 were round 1's).
#load "../refs.fsx"
#load "../act-journey/openings.fsx"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Text.Json.Nodes
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open Openings

let private args = fsi.CommandLineArgs |> Array.skip 1
let private journey = Path.Combine(__SOURCE_DIRECTORY__, "..", "act-journey")

let private read (file: string) =
    [ for world in JsonDocument.Parse(File.ReadAllText(Path.Combine(journey, file))).RootElement.EnumerateArray() ->
          written world ]

let private worlds (set: string) =
    match set with
    | "tune" -> read "play-worlds.json"
    | "new" -> read (Path.Combine("..", "event-place-469", "worlds-k.json"))
    | "fresh" -> read (Path.Combine("..", "event-place-469", "worlds-l.json"))
    | _ ->
        let all = read (Path.Combine("shut", "worlds.json")) |> Map.ofList

        [ for line in File.ReadAllLines(Path.Combine(journey, "shut", "draw.tsv")) do
              match line.Split '\t' with
              | [| id; "reserve" |] -> yield id, all[id]
              | _ -> () ]

// ---------- The field ----------

let private parse (text: string) = (JsonNode.Parse text).AsObject()
let private text (node: JsonNode) = node.GetValue<string>()

let private strings (values: string list) =
    JsonArray [| for value in values -> JsonValue.Create value :> JsonNode |]

/// The properties of an object schema with `name` put before `before` (the order the model writes them in).
let private putBefore (before: string) (name: string) (schema: JsonNode) (node: JsonObject) =
    let properties = node["properties"].AsObject()
    let entries = [ for pair in properties -> pair.Key, pair.Value.DeepClone() ]
    let rebuilt = JsonObject()

    for key, value in entries do
        if key = before then
            rebuilt[name] <- schema

        rebuilt[key] <- value

    node["properties"] <- rebuilt
    node["required"].AsArray().Add(JsonValue.Create name)

let private placeList (ids: string list) (least: int) =
    parse
        $"""{{"type":"array","minItems":{least},"maxItems":{ids.Length},"items":{{"type":"object","properties":{{"Id":{{"type":"string","enum":{JsonSerializer.Serialize ids}}},"Name":{{"type":"string"}},"Role":{{"type":"string"}},"Safety":{{"type":"string","enum":["Safe","Dangerous"]}},"Hub":{{"type":"string","enum":["Hub","NotHub"]}}}},"required":["Id","Name","Role","Safety","Hub"],"additionalProperties":false}}}}"""

let private addPlace (ids: string list) (node: JsonNode) =
    let item = node.AsObject()
    item["properties"].AsObject()["Place"] <- parse $"""{{"type":"string","enum":{JsonSerializer.Serialize ids}}}"""
    item["required"].AsArray().Add(JsonValue.Create "Place")

let private start = "START"
let private spineIds = [ "P1"; "P2"; "P3"; "P4"; "P5" ]
let private newIds = [ "N1"; "N2" ]

let private spineSchema =
    let root = parse Schema.arcSpine
    root |> putBefore "Cast" "Places" (placeList spineIds 1)
    addPlace (start :: spineIds) root["properties"].["Acts"].["items"].["properties"].["TurningPoint"]
    root.ToJsonString()

let private detailSchema (nodes: int) (known: string list) =
    let root = parse (Schema.arcDetail nodes)
    root |> putBefore "Cast" "NewPlaces" (placeList newIds 0)
    addPlace (start :: known @ newIds) root["properties"].["Beats"].["items"]
    root.ToJsonString()

let private spineAsk (startName: string) =
    String.concat
        "\n"
        [ ""
          ""
          $"Before the Cast, write Places: the places the story's events happen at, besides {startName}. Each has an Id (P1, then P2 and so on), a Name, a Role (one line), Safety and Hub. A place is somewhere a person can walk to and stand in, never a person or a thing. Do not list them under Cast too."
          $"Each TurningPoint also has Place: the id of the place where it happens, or START for {startName}. What says nothing that could only happen elsewhere." ]

let private placeLines (places: (string * string) list) =
    places |> List.map (fun (id, name) -> $"  {id} = {name}") |> String.concat "\n"

let private detailAsk (places: (string * string) list) =
    String.concat
        "\n"
        [ ""
          ""
          "THE PLACES:"
          placeLines places
          "Each beat also has Place: the id of the place where it happens. If a beat must happen at a place that is not listed, write it first in NewPlaces (Id N1 or N2, Name, Role, Safety, Hub); else NewPlaces is an empty list." ]

/// The places of one world's plan as the calls go.
type private Held =
    { mutable Places: (string * string) list
      /// The place name of each beat of act 1, the turning point last; None: none.
      mutable Turn: string option
      mutable Nodes: string option list
      mutable Misses: string list }

/// The places written, put into the cast; the cast's own entry wins where both have a name.
let private intoCast (root: JsonObject) (field: string) (held: Held) =
    let cast = root["Cast"].AsArray()

    let known =
        [ for entry in cast -> (text entry["Name"]).Trim().ToLowerInvariant() ]

    for place in root[field].AsArray() do
        let name = (text place["Name"]).Trim()
        held.Places <- held.Places @ [ text place["Id"], name ]

        if not (List.contains (name.ToLowerInvariant()) known) then
            cast.Add(
                parse
                    $"""{{"Name":{JsonSerializer.Serialize name},"Role":{JsonSerializer.Serialize(text place["Role"])},"Kind":"Place","Wants":"","Safety":"{text place["Safety"]}","Hub":"{text place["Hub"]}","Pronouns":"It"}}"""
            )

    root.Remove field |> ignore

/// The chosen place, first among the needs and the only place there. The name, if the id is one.
let private choose (held: Held) (placeNames: string list) (node: JsonObject) : string option =
    let id = text node["Place"]

    let name =
        held.Places |> List.tryFind (fun (known, _) -> known = id) |> Option.map snd

    let isPlace (need: string) =
        placeNames |> List.exists (fun other -> String.Equals(other, need, StringComparison.OrdinalIgnoreCase))

    let others = [ for need in node["Needs"].AsArray() -> text need ] |> List.filter (isPlace >> not)
    node.Remove "Place" |> ignore
    node["Needs"] <- strings (Option.toList name @ others)
    name

let private unknownIds (held: Held) (nodes: JsonNode seq) =
    let ids = held.Places |> List.map fst
    [ for node in nodes -> text node["Place"] ] |> List.filter (fun id -> not (List.contains id ids))

let private back<'T> (node: JsonObject) : Result<'T, string> =
    let value = node.Deserialize<'T>(Json.options)
    if isNull (box value) then Error "empty" else Ok value

let private ask (engine: Engine) (name: string) (schema: string) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ = Llm.runJson<JsonObject> engine.ArcWriter name schema prompt ct
        return result
    }

let private bare (name: string) =
    if name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) then name.Substring 4 else name

/// The places an event may have a clue laid at before it: the start and the places of those listed before it.
let private earlierPlaces (startName: string) (places: string option list) (index: int) =
    startName :: (places |> List.truncate index |> List.choose id)
    |> List.distinct
    |> List.filter (fun name -> Some name <> places[index])

/// The events (by index) with no clue at an earlier place that names their own place.
let private lacking (startName: string) (places: string option list) (routes: (string * string) list list) =
    [ for index in 1 .. places.Length - 1 do
          match places[index] with
          | Some own when own <> startName ->
              let earlier = earlierPlaces startName places index

              let laid =
                  routes[index]
                  |> List.exists (fun (via, clue: string) ->
                      List.contains via earlier && clue.Contains(bare own, StringComparison.OrdinalIgnoreCase))

              if not laid then
                  yield index
          | _ -> () ]

let private wayLines (startName: string) (keys: string list) (places: string option list) (indices: int list) =
    [ for index in indices do
          match places[index] with
          | Some own ->
              let earlier = String.concat " or " (earlierPlaces startName places index)
              yield $"- [{keys[index]}]: one route's Via is {earlier}, and its Text names {own}."
          | None -> () ]

let private draftedRoutes (keys: string list) (drafted: ArcDraft.Routes) =
    keys
    |> List.map (fun key ->
        drafted.Beats
        |> List.filter (fun entry -> entry.Beat = key)
        |> List.collect _.Routes
        |> List.map (fun route -> route.Via.Trim(), route.Text))

let private fieldWriter (engine: Engine) (startName: string) (held: Held) (writer: ArcStep.ArcWriter) =
    let spine (prompt: string) (ct: CancellationToken) =
        task {
            held.Places <- [ start, startName ]
            let prompt = prompt + spineAsk startName
            let turns (root: JsonObject) = [ for act in root["Acts"].AsArray() -> act["TurningPoint"] ]

            let tidy (root: JsonObject) =
                held.Places <- [ start, startName ]
                intoCast root "Places" held

            match! ask engine "spine" spineSchema prompt ct with
            | Error error -> return Error error
            | Ok first ->
                tidy first
                let missed = unknownIds held (turns first)

                let! final =
                    if missed.IsEmpty then
                        Task.FromResult(Ok first)
                    else
                        task {
                            held.Misses <- held.Misses @ [ "spine asked again" ]
                            let written = held.Places |> List.map fst |> String.concat ", "
                            let note = $"\n\nA TurningPoint chose a place that Places does not hold. Places held only {written}. List every place first."

                            match! ask engine "spine" spineSchema (prompt + note) ct with
                            | Error error -> return Error error
                            | Ok again ->
                                tidy again
                                return Ok again
                        }

                match final with
                | Error error -> return Error error
                | Ok root ->
                    for miss in unknownIds held (turns root) do
                        held.Misses <- held.Misses @ [ $"turning point with no place ({miss})" ]

                    let castPlaces = held.Places |> List.map snd

                    let chosen =
                        [ for turn in turns root -> choose held castPlaces (turn.AsObject()) ]

                    held.Turn <- List.head chosen
                    return back<ArcDraft.Spine> root
        }

    let detail (nodes: int) (prompt: string) (ct: CancellationToken) =
        task {
            let spinePlaces = held.Places |> List.filter (fun (id, _) -> not (List.contains id newIds))
            held.Places <- spinePlaces
            let ids = spinePlaces |> List.map fst |> List.filter ((<>) start)

            let request = prompt + detailAsk spinePlaces

            let write (request: string) =
                task {
                    held.Places <- spinePlaces

                    match! ask engine "detail" (detailSchema nodes ids) request ct with
                    | Error error -> return Error error
                    | Ok root ->
                        intoCast root "NewPlaces" held
                        return Ok root
                }

            let beatsOf (root: JsonObject) = [ for beat in root["Beats"].AsArray() -> beat.AsObject() ]

            let! written =
                task {
                    match! write request with
                    | Ok first when not (unknownIds held (beatsOf first |> Seq.cast<JsonNode>)).IsEmpty ->
                        held.Misses <- held.Misses @ [ "detail asked again" ]

                        return!
                            write (
                                request
                                + "\n\nA beat chose N1 or N2 without writing it in NewPlaces. Write every new place there first."
                            )
                    | first -> return first
                }

            match written with
            | Error error -> return Error error
            | Ok root ->
                let beats = beatsOf root

                for miss in unknownIds held (beats |> Seq.cast<JsonNode>) do
                    held.Misses <- held.Misses @ [ $"event with no place ({miss})" ]

                let castPlaces = held.Places |> List.map snd
                held.Nodes <- [ for beat in beats -> choose held castPlaces beat ]
                return back<ArcDraft.Detail> root
        }

    let routes (keys: string list) (sites: string list) (prompt: string) (ct: CancellationToken) =
        task {
            let places = held.Nodes @ [ held.Turn ]
            let all = [ 1 .. places.Length - 1 ]

            let way = wayLines startName keys places all

            let prompt =
                if way.IsEmpty then
                    prompt
                else
                    prompt
                    + "\n\nTHE WAY THERE, a clue that sends the party on from an earlier place:\n"
                    + String.concat "\n" way

            match! writer.Routes keys sites prompt ct with
            | Error error -> return Error error
            | Ok first ->
                let missed = lacking startName places (draftedRoutes keys first)

                if missed.IsEmpty then
                    return Ok first
                else
                    held.Misses <- held.Misses @ [ $"routes asked again ({missed.Length})" ]

                    let note =
                        "\n\nThese are still missing. Write all the routes again:\n"
                        + String.concat "\n" (wayLines startName keys places missed)

                    match! writer.Routes keys sites (prompt + note) ct with
                    | Error _ -> return Ok first
                    | Ok again -> return Ok again
        }

    { writer with
        Spine = spine
        Detail = detail
        Routes = routes }

// ---------- Places first (arm J) ----------

/// Act 1's call writes `count` places after the start, in the order they are walked, before its events.
let private waySchema (nodes: int) (count: int) (ownEnd: bool) =
    let root = parse (Schema.arcDetail nodes)

    let places =
        parse
            $"""{{"type":"array","minItems":{count},"maxItems":{count},"items":{{"type":"object","properties":{{"Name":{{"type":"string"}},"What":{{"type":"string"}},"Lives":{{"type":"string"}},"Safety":{{"type":"string","enum":["Safe","Dangerous"]}},"Hub":{{"type":"string","enum":["Hub","NotHub"]}}}},"required":["Name","What","Lives","Safety","Hub"],"additionalProperties":false}}}}"""

    root |> putBefore "Cast" "Places" places

    // Arm K: the place where the act ends is a field of its own.
    if ownEnd then
        root |> putBefore "Cast" "EndPlace" (places["items"].DeepClone())

    root.ToJsonString()

let private wayAsk (startName: string) (count: int) (turn: string) (last: (string * string) option) =
    let written =
        match count with
        | 1 -> "the one place"
        | _ -> "the two places"

    let beats =
        match last with
        | Some(name, _) -> $"Beat 1 happens at {startName}, beat 2 at the place you wrote, beat 3 at {name}."
        | None -> $"Beat 1 happens at {startName}, beat 2 at your first new place, beat 3 at your second."

    String.concat
        "\n"
        [ yield ""
          yield ""
          yield $"THE WAY OF THIS ACT: the party walks from {startName} to further places, in order."

          match last with
          | Some(name, role) ->
              yield $"The last place on the way is {name}: {role}. First write Places: {written} the way goes through before it."
          | None ->
              yield $"First write Places: {written} the way goes to, in order. The act's turning point is: {turn} The last place is where that happens."

          yield "For each: Name, What (what is there, one line), Lives (who lives or works there, or nobody), Safety, Hub. A place is somewhere a person can walk to and stand in, near enough to walk to. No place is the start or another place again."
          yield $"Then the beats, one at each place, in this order. {beats} Each beat's What happens at its place and draws on what is there and who lives there." ]

type private Way =
    { mutable Turn: string
      mutable Last: (string * string) option
      mutable Places: string list }

let private sameName (one: string) (other: string) =
    String.Equals(bare (one.Trim()), bare (other.Trim()), StringComparison.OrdinalIgnoreCase)

/// Arm K: the act's ending event is given as text already written, and has a last place of its own.
let private endAsk (startName: string) (turn: string) (last: (string * string) option) =
    String.concat
        "\n"
        [ yield ""
          yield ""
          yield $"THE WAY OF THIS ACT: the party walks from {startName} to further places, in order."
          yield $"The act ends with this event, already written: {turn}"

          match last with
          | Some(name, role) ->
              yield $"The last place of the way is {name}: {role}. First write Places: the two places the way goes through before it, in order."
          | None ->
              yield "First write Places: the two places the way goes through first, in order. Then EndPlace: the last place of the way, where that event happens."

          yield "For each: Name, What (what is there, one line), Lives (who lives or works there, or nobody), Safety, Hub. A place is somewhere a person can walk to and stand in, near enough to walk to. No place is the start or another place again."
          yield $"Then the beats, one at each place, in this order: beat 1 at {startName}, beat 2 at the first place, beat 3 at the second. Each beat's What happens at its place, draws on what is there and who lives there, and points the party on to the next place." ]

let private journeyWriter (engine: Engine) (arm: string) (startName: string) (way: Way) (writer: ArcStep.ArcWriter) =
    let spine (prompt: string) (ct: CancellationToken) =
        task {
            let! result = writer.Spine prompt ct

            match result with
            | Ok made ->
                let turn = made.Acts.Head.TurningPoint
                way.Turn <- turn.What

                way.Last <-
                    turn.Needs
                    |> List.tryPick (fun need ->
                        made.Cast
                        |> List.tryFind (fun entry ->
                            entry.Kind = ArcDraft.Place
                            && sameName entry.Name need
                            && not (sameName entry.Name startName))
                        |> Option.map (fun entry -> entry.Name, entry.Role))
            | Error _ -> ()

            return result
        }

    let detail (nodes: int) (prompt: string) (ct: CancellationToken) =
        task {
            let ownEnd = arm = "K" && way.Last.IsNone
            let count = if arm = "J" && way.Last.IsSome then 1 else 2

            let request =
                prompt
                + match arm with
                  | "K" -> endAsk startName way.Turn way.Last
                  | _ -> wayAsk startName count way.Turn way.Last
            let taken = startName :: (way.Last |> Option.map fst |> Option.toList)

            let names (root: JsonObject) =
                [ for place in root["Places"].AsArray() -> (text place["Name"]).Trim()
                  if ownEnd then
                      yield (text root["EndPlace"].["Name"]).Trim() ]

            let repeated (root: JsonObject) =
                let all = taken @ names root
                all |> List.indexed |> List.exists (fun (i, one) -> all |> List.skip (i + 1) |> List.exists (sameName one))

            let! written =
                task {
                    match! ask engine "detail" (waySchema nodes count ownEnd) request ct with
                    | Ok first when repeated first ->
                        return!
                            ask
                                engine
                                "detail"
                                (waySchema nodes count ownEnd)
                                (request + "\n\nThe places must all differ from each other and from the start. Write again.")
                                ct
                    | first -> return first
                }

            match written with
            | Error error -> return Error error
            | Ok root ->
                let added = names root
                way.Places <- startName :: added @ (way.Last |> Option.map fst |> Option.toList)

                if ownEnd then
                    root["Places"].AsArray().Add(root["EndPlace"].DeepClone())
                    root.Remove "EndPlace" |> ignore

                for place in root["Places"].AsArray() do
                    let what, lives, name = text place["What"], text place["Lives"], text place["Name"]
                    place["Role"] <- JsonValue.Create($"{what} {lives}".Trim())
                    place["Id"] <- JsonValue.Create name

                let held =
                    { Places = []
                      Turn = None
                      Nodes = []
                      Misses = [] }

                intoCast root "Places" held
                let allPlaces = way.Places

                for index, beat in List.indexed [ for beat in root["Beats"].AsArray() -> beat.AsObject() ] do
                    let others =
                        [ for need in beat["Needs"].AsArray() -> text need ]
                        |> List.filter (fun need -> not (allPlaces |> List.exists (sameName need)))

                    let here = allPlaces |> List.tryItem index |> Option.toList
                    beat["Needs"] <- strings (here @ others)

                return back<ArcDraft.Detail> root
        }

    { writer with
        Spine = spine
        Detail = detail }

// ---------- One object for each stop (arm L) ----------

/// The act's detail with no list of events apart from the places: the end place first, then three stops, each one object
/// with its place and its event. The first stop is the start, by the schema.
let private stopSchema (nodes: int) (startName: string) (last: string option) =
    let root = parse (Schema.arcDetail nodes)
    let properties = root["properties"].AsObject()
    let beat = properties["Beats"].["items"].ToJsonString()
    let words (value: string) = $"""{{"type":"string","enum":[{JsonSerializer.Serialize value}]}}"""
    let free = """{"type":"string"}"""

    let place (name: string) (more: (string * string) list) =
        let fields =
            [ "Name", name
              "What", free
              "Lives", free
              "Safety", """{"type":"string","enum":["Safe","Dangerous"]}"""
              "Hub", """{"type":"string","enum":["Hub","NotHub"]}""" ]
            @ more

        let body = [ for field, shape in fields -> $"\"{field}\":{shape}" ] |> String.concat ","
        let required = JsonSerializer.Serialize(List.map fst fields)
        parse $"""{{"type":"object","properties":{{{body}}},"required":{required},"additionalProperties":false}}"""

    let endName = last |> Option.map words |> Option.defaultValue free
    let rebuilt = JsonObject()
    rebuilt["EndPlace"] <- place endName []
    rebuilt["Cast"] <- properties["Cast"].DeepClone()
    rebuilt["Stop1"] <- place (words startName) [ "Event", beat ]
    rebuilt["Stop2"] <- place free [ "Reached", free; "Event", beat ]
    rebuilt["Stop3"] <- place free [ "Reached", free; "Event", beat ]
    root["properties"] <- rebuilt
    root["required"] <- strings [ "EndPlace"; "Cast"; "Stop1"; "Stop2"; "Stop3" ]
    root.ToJsonString()

let private stopAsk (startName: string) (turn: string) (last: (string * string) option) =
    String.concat
        "\n"
        [ yield ""
          yield ""
          yield $"THE WAY OF THIS ACT: the party walks from {startName} to further places, in order."
          yield $"The act ends with this event, already written: {turn}"

          match last with
          | Some(name, role) -> yield $"First write EndPlace, the place where that event happens: {name}: {role}."
          | None ->
              yield "First write EndPlace: the place where that event happens. If the sentence already says or shows where it happens, it is that place. If it does not, it is the last place of the way."

          yield $"Then Stop1, Stop2 and Stop3, the stops on the way there. Stop1 is {startName}. Stop2 and Stop3 are further places, neither of them the start or the end place."
          yield "For each: Name, What (what is there, one line), Lives (who lives or works there, or nobody), Safety, Hub, Reached (how the party gets there from the stop before, a few words), and Event: the beat that happens at this stop. It draws on what is there and who lives there, and points the party on to the next stop. The three Events are the three beats. They happen before the ending and lead to it; none of them is the ending or shows what it shows."
          yield "A place is somewhere a person can walk to and stand in, near enough to walk to." ]

let private lineWriter (engine: Engine) (startName: string) (way: Way) (writer: ArcStep.ArcWriter) =
    let detail (nodes: int) (prompt: string) (ct: CancellationToken) =
        task {
            let request = prompt + stopAsk startName way.Turn way.Last
            let schema = stopSchema nodes startName (way.Last |> Option.map fst)
            let named (root: JsonObject) (field: string) = (text root[field].["Name"]).Trim()

            // The end place may be the start; no other two places are one.
            let repeated (root: JsonObject) =
                let second, third, last = named root "Stop2", named root "Stop3", named root "EndPlace"

                sameName second third
                || [ second; third ] |> List.exists (fun one -> sameName one startName || sameName one last)

            let! written =
                task {
                    match! ask engine "detail" schema request ct with
                    | Ok first when repeated first ->
                        return!
                            ask
                                engine
                                "detail"
                                schema
                                (request + "\n\nStop2 and Stop3 must differ from each other, from the start and from the end place. Write again.")
                                ct
                    | first -> return first
                }

            match written with
            | Error error -> return Error error
            | Ok root ->
                let second, third, last = named root "Stop2", named root "Stop3", named root "EndPlace"
                let allPlaces = [ startName; second; third; last ]
                way.Places <- allPlaces
                let places = JsonArray()

                for field in [ "Stop2"; "Stop3"; "EndPlace" ] do
                    let place = root[field].AsObject()
                    let what, lives, name = text place["What"], text place["Lives"], text place["Name"]

                    if not (sameName name startName) then
                        places.Add(
                            parse
                                $"""{{"Id":{JsonSerializer.Serialize name},"Name":{JsonSerializer.Serialize name},"Role":{JsonSerializer.Serialize($"{what} {lives}".Trim())},"Safety":"{text place["Safety"]}","Hub":"{text place["Hub"]}"}}"""
                        )

                root["Places"] <- places

                let held =
                    { Places = []
                      Turn = None
                      Nodes = []
                      Misses = [] }

                intoCast root "Places" held
                let beats = JsonArray()

                for index, field in List.indexed [ "Stop1"; "Stop2"; "Stop3" ] do
                    let beat = root[field].["Event"].DeepClone().AsObject()

                    let others =
                        [ for need in beat["Needs"].AsArray() -> text need ]
                        |> List.filter (fun need -> not (allPlaces |> List.exists (sameName need)))

                    beat["Needs"] <- strings (allPlaces[index] :: others)
                    beats.Add beat

                for field in [ "Stop1"; "Stop2"; "Stop3"; "EndPlace" ] do
                    root.Remove field |> ignore

                root["Beats"] <- beats
                return back<ArcDraft.Detail> root
        }

    { writer with Detail = detail }

// ---------- One plan ----------

let private placeOfBeat (arc: Arc) (beat: Beat) =
    beat.Needs
    |> List.tryPick (fun key ->
        StoryArc.tryCast key arc
        |> Option.filter (fun entry -> entry.Kind = CastPlace)
        |> Option.map _.Name)

let private plan (engine: Engine) (arm: string) (id: string) (spec: Setup.OpeningSpec) =
    task {
        let events =
            match Setup.opening spec with
            | Ok events -> events
            | Error problems -> failwithf "%A" problems

        let world = Evolve.fold Evolve.empty events
        let startName = world.Locations[world.PartyLocation].Name

        let held =
            { Places = []
              Turn = None
              Nodes = []
              Misses = [] }

        let way = { Turn = ""; Last = None; Places = [] }
        let detailSeconds = Collections.Generic.List<float>()

        let writer =
            let today = ArcStep.writer engine

            let armed =
                match arm with
                | "F" -> fieldWriter engine startName held today
                | "J"
                | "K" -> journeyWriter engine arm startName way today
                // The spine as in the others (it sets the turning point and the place it names), then the stops.
                | "L" -> journeyWriter engine arm startName way today |> lineWriter engine startName way
                | _ -> today

            { armed with
                // Clues come after the events and are on no sheet of J: left out to save the GPU. Three empty ones each.
                Routes =
                    fun keys sites prompt ct ->
                        if Environment.GetEnvironmentVariable "NO_CLUES" <> "1" then
                            armed.Routes keys sites prompt ct
                        else
                            let clue: ArcDraft.Route =
                                { Text = "A letter speaks of it."
                                  Via = "anywhere" }

                            let made: ArcDraft.Routes =
                                { Beats = [ for key in keys -> { Beat = key; Routes = List.replicate 3 clue } ] }

                            Task.FromResult(Ok made)
                Detail =
                    fun nodes prompt ct ->
                        task {
                            let clock = Stopwatch.StartNew()
                            let! result = armed.Detail nodes prompt ct
                            detailSeconds.Add clock.Elapsed.TotalSeconds
                            return result
                        } }

        let clock = Stopwatch.StartNew()
        let! drafted = ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None

        match drafted with
        | Error error ->
            printfn "%s %s: FAILED %s" arm id error
            return None
        | Ok(made, problem) ->
            let arc = (Evolve.fold world made).Arc.Value
            let act1 = StoryArc.beatsOf 1 arc |> List.sortBy _.Turn
            let places = act1 |> List.map (placeOfBeat arc)

            let castName (key: CastKey) =
                StoryArc.tryCast key arc |> Option.map _.Name |> Option.defaultValue "anywhere"

            let routes =
                act1
                |> List.map (fun beat ->
                    beat.Routes
                    |> List.map (fun route ->
                        (route.Via |> Option.map castName |> Option.defaultValue "anywhere"), route.Text))

            let event (beat: Beat) =
                {| Act = beat.Act
                   Turn = beat.Turn
                   What = beat.What
                   Lead = beat.Lead
                   // Arm K: code gives act 1's ending the last place of the way.
                   Place =
                    if (arm = "K" || arm = "L") && beat.Turn && beat.Act = 1 then
                        List.tryLast way.Places
                    else
                        placeOfBeat arc beat
                   Routes =
                    [ for route in beat.Routes ->
                          {| Via = route.Via |> Option.map castName |> Option.defaultValue "anywhere"
                             Text = route.Text |} ] |}

            let later =
                [ 1 .. places.Length - 1 ]
                |> List.filter (fun index -> places[index] |> Option.exists ((<>) startName))

            let missing = lacking startName places routes
            let seconds = clock.Elapsed.TotalSeconds

            let events =
                (act1 |> List.map event)
                @ (arc.Beats |> List.filter (fun beat -> beat.Turn && beat.Act > 1) |> List.map event)

            printfn
                "%s %s: %.0f s; events %d, with a place %d; later %d, without a way %d; %A"
                arm
                id
                seconds
                events.Length
                (events |> List.filter _.Place.IsSome |> List.length)
                later.Length
                missing.Length
                held.Misses

            return
                Some(
                    Json.serialize
                        {| Arm = arm
                           World = id
                           Problem = Option.defaultValue "" problem
                           Start = startName
                           StartText = spec.StartDescription
                           Title = spec.Bible.Title
                           Throughline = arc.Throughline
                           Situation = arc.Opening.Situation
                           Present = arc.Opening.Present |> List.map castName
                           Question = arc.Acts.Head.Question
                           Cast =
                            [ for entry in arc.Cast ->
                                  {| Name = entry.Name
                                     Kind = string entry.Kind
                                     Role = entry.Role |} ]
                           Events = events
                           Ending = arc.Ending
                           Acts =
                            [ for act in arc.Acts ->
                                  {| Question = act.Question
                                     Front = act.Front.Name
                                     Wants = act.Front.Wants
                                     Steps = act.Front.Steps |} ]
                           Way = way.Places
                           DetailSeconds = List.ofSeq detailSeconds
                           Later = later.Length
                           WithoutWay = missing.Length
                           Misses = held.Misses
                           Seconds = seconds |}
                )
    }

let private run () =
    let arm, set, from, upTo, out = args[0], args[1], int args[2], int args[3], args[4]
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

    for id, spec in (worlds set)[from .. upTo - 1] do
        match (plan engine arm id spec).Result with
        | Some line -> File.AppendAllText(out, line + "\n")
        | None -> ()

run ()
