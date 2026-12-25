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
