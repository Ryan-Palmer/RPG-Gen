/// Campaign files (#515, docs/design/campaign-file.md): ours in `campaigns/`, which is public, and the player's own in
/// `worlds/campaigns/`, which git ignores. The files are read and never written. One that is not whole is refused with every
/// reason, and harms nothing.
module RPGGen.Engine.CampaignStore

open System.IO
open System.Text.Json
open System.Text.Json.Nodes
open RPGGen.Core

/// A campaign that can be begun: the file, the start it names, who lives in its region and the events of page 0.
type Ready =
    { Campaign: Campaign.Campaign
      Spec: Setup.OpeningSpec
      Residents: Resident list
      Events: Event list }

/// A file that is no campaign, and why.
type Unread = { File: string; Reasons: string list }

/// The fields of `written` that are not in `kept`, by their paths: a misspelt field is otherwise passed over in silence.
let rec private unknown (path: string) (written: JsonNode | null) (kept: JsonNode | null) : string list =
    match written, kept with
    | (:? JsonObject as written), (:? JsonObject as kept) ->
        [ for field in written do
              if not (isNull field.Value) then
                  let path = if path = "" then field.Key else $"{path}.{field.Key}"

                  if kept.ContainsKey field.Key then
                      yield! unknown path field.Value kept[field.Key]
                  else
                      $"there is no field {path}" ]
    | (:? JsonArray as written), (:? JsonArray as kept) when written.Count = kept.Count ->
        [ for index in 0 .. written.Count - 1 do
              yield! unknown $"{path}[{index + 1}]" written[index] kept[index] ]
    | _ -> []

/// These words as JSON. One field written twice in one place is refused.
let private tree (text: string) =
    try
        Ok(JsonNode.Parse(text, documentOptions = JsonDocumentOptions(AllowDuplicateProperties = false)))
    with :? JsonException as error ->
        Error error.Message

/// The most letters that the reviser's request may have as the story begins, with everybody counted as met. It has the whole plan and every place, person
/// and thing, and the longest story played added 12,000 letters to it: with its rules and its answer (3,000 tokens) that
/// comes to about 12,000 tokens (four letters each), in a window of 12,288 (docs/design/campaign-file.md, "Size").
let private longestRequest = 20000

/// Why this plan is too long for the reviser, if it is.
let private tooLong (events: Event list) =
    let world = Evolve.fold Evolve.empty events

    match world.Arc |> Option.map (fun arc -> ArcPrompts.reviseUser world [] arc (ActBreak 1)) with
    | Some request when request.Length > longestRequest ->
        Error
            [ $"the plan is too long: its reviser would read {request.Length} letters, more than {longestRequest}; it needs shorter lines, or fewer events, places, people or things" ]
    | _ -> Ok events

/// Every line of the file with its path, but for the heroes' own.
let rec private linesOf (path: string) (node: JsonNode | null) : (string * string) list =
    match node with
    | :? JsonObject as fields ->
        [ for field in fields do
              if not (path = "Start.Own" && field.Key = "Party") then
                  yield! linesOf (if path = "" then field.Key else $"{path}.{field.Key}") field.Value ]
    | :? JsonArray as items ->
        [ for index in 0 .. items.Count - 1 do
              yield! linesOf $"{path}[{index + 1}]" items[index] ]
    | :? JsonValue as value when value.GetValueKind() = JsonValueKind.String -> [ path, value.GetValue<string>() ]
    | _ -> []

/// The lines that name one of the file's heroes: the player may bring others in their place (#577).
let private namesHeroes (tree: JsonNode | null) (spec: Setup.OpeningSpec) =
    let lines = linesOf "" tree

    [ for hero in spec.Party do
          for path, line in lines do
              if PlayersView.mayTell (EntityRef.Character(CharacterId ""), hero.Name) line then
                  $"{path} names {hero.Name}, and the player may bring other heroes" ]

/// The campaign that these words are, ready to begin, or every reason why they are none.
let read (text: string) : Result<Ready, string list> =
    match
        tree text
        |> Result.bind (fun tree ->
            Json.deserialize<Campaign.Campaign> text |> Result.map (fun campaign -> tree, campaign))
    with
    | Error error -> Error [ $"it is not a campaign: {error}" ]
    | Ok(tree, campaign) ->
        match unknown "" tree (JsonNode.Parse(Json.serialize campaign)) with
        | [] ->
            let start =
                match campaign.Start with
                | Campaign.Own spec -> Ok spec
                | Campaign.Land key ->
                    Lands.openings.TryFind key
                    |> Option.map Ok
                    |> Option.defaultValue (Error [ $"there is no land '{key}'" ])

            start
            |> Result.bind (fun spec ->
                Campaign.opening spec campaign
                |> Result.bind (fun events ->
                    match namesHeroes tree spec with
                    | [] -> Ok events
                    | reasons -> Error reasons)
                |> Result.bind tooLong
                |> Result.map (fun events ->
                    { Campaign = campaign
                      Spec = spec
                      Residents = []
                      Events = events }))
        | reasons -> Error reasons

/// Page 0's events with who lives there. None: nothing is added.
let private settled (residents: Resident list) (events: Event list) =
    if residents.IsEmpty then events else events @ [ ResidentsKnown residents ]

/// Page 0's events with these heroes in place of the file's own (#577), or why they cannot be.
let withHeroes (heroes: Setup.PcSpec list) (ready: Ready) : Result<Event list, string list> =
    Campaign.openingWith heroes ready.Spec ready.Campaign |> Result.map (settled ready.Residents)

/// The campaign of this file. Its region's file, if it names one, lies in the folder above.
let readFile (path: string) : Result<Ready, string list> =
    try
        read (File.ReadAllText path)
        |> Result.bind (fun ready ->
            match ready.Campaign.Region with
            | None -> Ok ready
            | Some id ->
                let above = Path.Combine(Path.GetDirectoryName(Path.GetFullPath path) |> string, "..")

                RegionStore.residents above id
                |> Result.map (fun residents ->
                    { ready with
                        Residents = residents
                        Events = settled residents ready.Events })
                |> Result.mapError (fun reason -> [ $"its Region '{id}': {reason}" ]))
    with error ->
        Error [ $"it cannot be read: {error.Message}" ]

/// Every campaign of these folders, by folder and then by file name; and the files that are none. An Id that an earlier one
/// has is refused.
let all (folders: string list) : Ready list * Unread list =
    let files =
        folders
        |> List.filter Directory.Exists
        |> List.collect (fun folder -> Directory.GetFiles(folder, "*.json") |> Array.sort |> Array.toList)

    let ready, unread =
        files
        |> List.fold
            (fun (ready: Ready list, unread) path ->
                let refused reasons =
                    ready,
                    { File = Path.GetFileName path
                      Reasons = reasons }
                    :: unread

                match readFile path with
                | Ok found when ready |> List.exists (fun other -> other.Campaign.Id = found.Campaign.Id) ->
                    refused [ $"another campaign has the Id {found.Campaign.Id}" ]
                | Ok found -> found :: ready, unread
                | Error reasons -> refused reasons)
            ([], [])

    List.rev ready, List.rev unread

/// The people of published stories, for `Engine.Published` (#516), from the player's own folder: the foes of its region
/// files, and everybody of its campaigns. Our own campaigns are no published stories.
let published (worlds: string) : string list =
    let campaigns, _ = all [ Path.Combine(worlds, "campaigns") ]
    RegionStore.foes worlds @ (campaigns |> List.collect _.Campaign.People |> List.map _.Name)
