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
      Safe: bool
      People: PersonRow list option }

type private PeopledRegion =
    {
        Name: string
        World: string option
        /// The year that the file is true for.
        Year: int option
        Places: PeopledPlace list
        People: PersonRow list option
    }

/// Who can be met in this region of a known world: the people of its safe places, and those of the whole region. Nobody of any
/// other place: they are mostly foes, and a name and a trade would give the story away. Nobody whose years are not known
/// to hold the file's.
let residents (folder: string) (id: string) : Result<Resident list, string> =
    let path = Path.Combine(folder, $"{id}.json")

    if Slug.ofName id <> id || not (File.Exists path) then
        Error "there is no such file"
    else
        File.ReadAllText path
        |> Json.deserialize<PeopledRegion>
        |> Result.mapError (fun error -> $"it is not a region: {error}")
        |> Result.bind (fun region ->
            match region.World, region.Year with
            | None, _ -> Error "it is of no known world"
            | _, None -> Error "it has no Year"
            | Some _, Some year ->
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

                Ok(
                    (region.Places
                     |> List.filter _.Safe
                     |> List.collect (fun place -> peopleOf (Some place.Name) place.People))
                    @ peopleOf None region.People
                ))
