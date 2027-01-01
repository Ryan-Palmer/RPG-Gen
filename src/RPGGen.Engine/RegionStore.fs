/// The player's own regions on disk (#514, docs/design/regions.md): worlds/<name>.json, one for each region. The files are
/// read and never written, and one that does not read is reported and left alone.
module RPGGen.Engine.RegionStore

open System.IO
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows

/// A file that is no region, and why.
type Unread = { File: string; Reason: string }

let private read (path: string) : Result<RegionRow, string> =
    try
        File.ReadAllText path
        |> Json.deserialize<RegionRow>
        |> Result.mapError (fun error -> $"it is not a region: {error}")
        |> Result.bind (fun region ->
            match Atlas.faults region with
            | [] -> Ok region
            | reasons -> Error(String.concat "; " reasons))
    with _ ->
        Error "it cannot be read just now"

/// Every region there is: ours, then those of the folder by file name; and the files that are none. An Id that an earlier
/// one has is refused. Without the folder, ours alone.
let all (folder: string) : RegionRow list * Unread list =
    let files =
        if Directory.Exists folder then
            Directory.GetFiles(folder, "*.json") |> Array.sort |> Array.toList
        else
            []

    let found, unread =
        files
        |> List.map (fun path -> Path.GetFileName path, read path)
        |> List.fold
            (fun (regions: RegionRow list, unread) (file, result) ->
                match result with
                | Ok region when regions |> List.exists (fun other -> other.Id = region.Id) ->
                    regions,
                    { File = file
                      Reason = $"another region has the Id {region.Id}" }
                    :: unread
                | Ok region -> region :: regions, unread
                | Error reason -> regions, { File = file; Reason = reason } :: unread)
            (List.rev Regions.regions, [])

    List.rev found, List.rev unread

/// What a file says of somebody, but for what they want and hide, which no story may hold (#516).
type private PersonRow =
    {
        Name: string
        Role: string
        Race: string option
        Sex: string option
        /// The first and the last year that it tells of them.
        Known: int list option
    }

type private PeopledPlace =
    { Name: string
      Map: RPGGen.Core.PlaceKind
      Safe: bool
      Hub: bool
      People: PersonRow list option }

/// A way out of the region. `To`: the region file that it leads to, and how many days off that land is on foot.
type private RoadRow = { To: string option; Days: int option }

type private PeopledRegion =
    {
        Name: string
        World: string option
        /// The year that the file is true for.
        Year: int option
        Places: PeopledPlace list
        People: PersonRow list option
        Ways: RoadRow list option
        /// How a story of the game's own begins there.
        Opening: Setup.OpeningSpec option
    }

let private readPeopled (path: string) : Result<PeopledRegion, string> =
    try
        File.ReadAllText path
        |> Json.deserialize<PeopledRegion>
        |> Result.mapError (fun error -> $"it is not a region: {error}")
    with error ->
        Error $"it cannot be read: {error.Message}"

/// Who can be met in this region in the year of its file: the people of its safe places, and those of the whole region. Nobody
/// of any other place: they are mostly foes, and a name and a trade would give the story away. Nobody whose years are not
/// known to hold that year.
let private peopleIn (year: int) (region: PeopledRegion) : Resident list =
    let isThen (person: PersonRow) =
        match person.Known with
        | Some [ first; last ] -> first <= year && year <= last
        | _ -> false

    let resident (place: string option) (person: PersonRow) : Resident =
        { // "Rowan (miller)": an encyclopedia's title.
          Name = person.Name.Split('(').[0].Trim()
          People = person.Race
          Pronouns =
            match person.Sex with
            | Some "female" -> Some Pronouns.She
            | Some "male" -> Some Pronouns.He
            | _ -> None
          Trade = person.Role
          At = place
          Land = region.Name }

    let peopleOf (place: string option) (people: PersonRow list option) =
        people |> Option.defaultValue [] |> List.filter isThen |> List.map (resident place)

    (region.Places
     |> List.filter _.Safe
     |> List.collect (fun place -> peopleOf (Some place.Name) place.People))
    @ peopleOf None region.People

/// Who can be met in the region with this Id, for a campaign that names it.
let residents (folder: string) (id: string) : Result<Resident list, string> =
    let path = Path.Combine(folder, $"{id}.json")

    if Slug.ofName id <> id || not (File.Exists path) then
        Error "there is no such file"
    else
        readPeopled path
        |> Result.bind (fun region ->
            match region.World, region.Year with
            | None, _ -> Error "it is of no known world"
            | _, None -> Error "it has no Year"
            | Some _, Some year -> Ok(peopleIn year region))

/// The people of the places that are not safe, in every region file: mostly the foes of published stories. A plan with one of
/// them is drawn again (#516); no story holds the list.
let foes (folder: string) : string list =
    if Directory.Exists folder then
        [ for path in Directory.GetFiles(folder, "*.json") |> Array.sort do
              for region in readPeopled path |> Result.toOption |> Option.toList do
                  for place in region.Places |> List.filter (_.Safe >> not) do
                      for person in Option.defaultValue [] place.People -> person.Name.Split('(').[0].Trim() ]
    else
        []

/// A known land that a story of the game's own can begin in (#516, docs/design/known-lands.md).
type KnownOpening =
    {
        Id: string
        World: string
        Spec: Setup.OpeningSpec
        /// The same as a land for the acts of a story, with the lands beside it.
        Land: StoryLand
    }

/// The opening of a region file, with what the file says of its places and people; None if it has none.
let private openingOf (id: string) (region: PeopledRegion) : Result<KnownOpening option, string> =
    match region.Opening, region.World with
    | None, _ -> Ok None
    | Some _, None -> Error "it has an Opening and is of no known world"
    | Some opening, Some world ->
        let spec =
            { opening with
                Land =
                    Some
                        { Name = region.Name
                          World = world
                          Places =
                            region.Places
                            |> List.map (fun place ->
                                { Name = place.Name
                                  Safe = place.Safe
                                  Hub = place.Hub
                                  Kind = place.Map })
                          Residents =
                            region.Year |> Option.map (fun year -> peopleIn year region) |> Option.defaultValue []
                          Cards = [] } }

        let isStart (place: PeopledPlace) = place.Safe && Slug.samePlace place.Name spec.StartName

        let isTold (hero: Setup.PcSpec) =
            spec.Land.Value.Residents |> List.exists (fun resident -> Residents.isSame hero.Name resident.Name)

        if spec.Bible.Title <> region.Name then
            Error "its Opening's Title is not the land's Name"
        elif not (region.Places |> List.exists isStart) then
            Error $"its Opening starts at {spec.StartName}, which is no safe place of the land"
        elif spec.Party |> List.exists isTold then
            Error "a hero of its Opening has the name of somebody who lives there"
        else
            Setup.opening spec
            |> Result.map (fun _ ->
                Some
                    { Id = id
                      World = world
                      Spec = spec
                      Land =
                        { Name = region.Name
                          World = Some world
                          Year = region.Year
                          Spec = spec
                          Beside = []
                          PeopleIn = fun year -> peopleIn year region
                          Joined = fun _ _ rows -> rows, [] } })
            |> Result.mapError (String.concat "; ")

/// The known lands that a story can begin in, by their files' names, and the files whose opening is refused. Without the folder,
/// none.
let openings (folder: string) : KnownOpening list * Unread list =
    let files =
        if Directory.Exists folder then
            Directory.GetFiles(folder, "*.json") |> Array.sort |> Array.toList
        else
            []

    let read =
        files
        |> List.map (fun path ->
            let id = Path.GetFileNameWithoutExtension path |> string
            let region = readPeopled path

            let roads =
                [ for region in Result.toOption region |> Option.toList do
                      for way in Option.defaultValue [] region.Ways do
                          match way.To, way.Days with
                          | Some other, Some days when days > 0 -> id, other, days
                          | _ -> () ]

            (Path.GetFileName path |> string, region |> Result.bind (openingOf id)), roads)

    let read, roads = List.unzip read
    let ready = read |> List.choose (snd >> Result.toOption >> Option.flatten)

    // A road goes both ways, whichever file tells of it.
    let beside (id: string) =
        List.concat roads
        |> List.choose (fun (one, other, days) ->
            if one = id then Some(other, days)
            elif other = id then Some(one, days)
            else None)
        |> List.distinctBy fst
        |> List.choose (fun (other, days) ->
            ready |> List.tryFind (fun land -> land.Id = other) |> Option.map (fun land -> land.Land.Name, days))

    ready
    |> List.map (fun land ->
        { land with
            Land.Beside = beside land.Id }),
    read
    |> List.choose (function
        | file, Error reason -> Some { File = file; Reason = reason }
        | _ -> None)
