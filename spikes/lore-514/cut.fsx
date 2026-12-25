/// #469 step B, no model: how far a region's ties cut the list, how large a region is in a prompt, and today's requests.
///   dotnet fsi cut.fsx
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Core.Tables.Rows
open RPGGen.Core.Tables
open RPGGen.Engine

let cases<'T> = [ for case in Reflection.FSharpType.GetUnionCases typeof<'T> -> Reflection.FSharpValue.MakeUnion(case, [||]) :?> 'T ]
let rows = Regions.regions
let ties (row: RegionRow) = row.Ties.Value
let gentle = rows |> List.filter (fun row -> not (List.contains Need.Harsh row.Needs))
printfn "rows %d, that a gentle world holds %d" rows.Length gentle.Length

let spread (label: string) (counts: int list) =
    let sorted = List.sort counts
    printfn "%s: least %d, median %d, most %d, under 4 in %d of %d" label sorted.Head sorted[sorted.Length / 2] (List.last sorted) (counts |> List.filter (fun count -> count < 4) |> List.length) counts.Length

let suits setting (row: RegionRow) = List.contains setting row.Settings
let serves aim row = List.contains aim (ties row).Aims
let bears nature row = not (List.contains nature (ties row).Never)
let has nature row = List.contains nature (ties row).Has
let count test = rows |> List.filter test |> List.length

for setting in cases<Setting> do printfn "%A %d" setting (count (suits setting))
for aim in cases<AimKind> do printfn "%A %d" aim (count (serves aim))
spread "aim" [ for aim in cases<AimKind> -> count (serves aim) ]
spread "aim, one nature not Never" [ for aim in cases<AimKind> do for nature in cases<Nature> -> count (fun row -> serves aim row && bears nature row) ]
spread "aim, one nature that it Has" [ for aim in cases<AimKind> do for nature in cases<Nature> -> count (fun row -> serves aim row && has nature row) ]
spread "setting, aim" [ for setting in cases<Setting> do for aim in cases<AimKind> -> count (fun row -> suits setting row && serves aim row) ]
spread "setting alone" [ for setting in cases<Setting> -> count (suits setting) ]

/// The land as the act's request would hold it.
let land (row: RegionRow) =
    [ yield $"THE LAND OF THIS ACT: {row.Name}. {row.Land}"
      for place in row.Places do
          let uses = (ties row).Uses |> List.tryFind (fun use' -> use'.Place = place.Name) |> Option.map (fun use' -> $"{use'.Does}") |> Option.defaultValue ""
          let safe = if place.Safe then "safe" else "dangerous"
          yield $"- {place.Name} ({safe}): {place.See} {place.Ask} {uses}"
      for danger in row.Dangers do yield $"- danger: {danger.Text}" ]
    |> String.concat "\n"

let sizes = rows |> List.map (land >> String.length) |> List.sort
printfn "land in letters: least %d, median %d, most %d" sizes.Head sizes[10] (List.last sizes)
let world = Evolve.fold Evolve.empty (Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A"))
printfn "spine: system %d, request %d letters" ArcPrompts.arcWriter.Length (ArcPrompts.spineUser None world [] world.Locations[world.PartyLocation]).Length
printfn "slots: thing %d of %d troubles; rows with a thing slot %d, with a person slot %d"
    (rows |> List.sumBy (fun row -> (ties row).Troubles |> List.filter (fun trouble -> trouble.Wants.Contains "{thing}") |> List.length))
    (rows |> List.sumBy (fun row -> (ties row).Troubles.Length))
    (count (fun row -> (ties row).Troubles |> List.exists (fun trouble -> trouble.Wants.Contains "{thing}")))
    (count (fun row -> (ties row).Troubles |> List.exists (fun trouble -> trouble.Wants.Contains "{person}")))
let using use' (row: RegionRow) = (ties row).Uses |> List.filter (fun uses -> List.contains use' uses.Does) |> List.length
printfn "places that guard or bar: %A" (rows |> List.map (fun row -> row.Places |> List.filter (fun place -> not place.Safe) |> List.length) |> List.countBy id |> List.sort)
printfn "places that hide, show or gather: %A" (rows |> List.map (fun row -> using PlaceUse.Hides row + using PlaceUse.Shows row + using PlaceUse.Gathers row) |> List.countBy id |> List.sort)

let either (one: Setting) (other: Setting) row = suits one row || suits other row
let pairs = [ for one in cases<Setting> do for other in cases<Setting> do if one < other then one, other ]
spread "two settings, aim" [ for one, other in pairs do for aim in cases<AimKind> -> count (fun row -> either one other row && serves aim row) ]
spread "two settings, aim, one nature not Never"
    [ for one, other in pairs do for aim in cases<AimKind> do for nature in cases<Nature> -> count (fun row -> either one other row && serves aim row && bears nature row) ]

/// Shorter: a place's name, whether it is safe, its use and what is seen; no Ask.
let short (row: RegionRow) =
    [ yield $"THE LAND OF THIS ACT: {row.Land}"
      for place in row.Places do
          let does = (ties row).Uses |> List.filter (fun uses -> uses.Place = place.Name) |> List.collect _.Does |> List.map (fun one -> $"{one}".ToLower()) |> String.concat ", "
          let safe = if place.Safe then "safe" else "dangerous"
          yield $"- {place.Name} ({safe}; {does}): {place.See}" ]
    |> String.concat "\n"
let shorter = rows |> List.map (short >> String.length) |> List.sort
printfn "short land in letters: least %d, median %d, most %d" shorter.Head shorter[10] (List.last shorter)
printfn "rows with a danger fair at level 1: %d, at 2: %d, at 3: %d; with a stat block at level 1: %d"
    (count (fun row -> row.Dangers |> List.exists (fun danger -> danger.Level <= 1))) (count (fun row -> row.Dangers |> List.exists (fun danger -> danger.Level <= 2)))
    (count (fun row -> row.Dangers |> List.exists (fun danger -> danger.Level <= 3))) (count (fun row -> row.Dangers |> List.exists (fun danger -> danger.Level <= 1 && danger.Foe.IsSome)))

// Today's requests on saved stories, as they stood at page 0.
let root = Store.StoriesRoot(System.IO.Path.Combine(__SOURCE_DIRECTORY__, "../../evals/ask"))
for file in System.IO.Directory.GetDirectories(System.IO.Path.Combine(__SOURCE_DIRECTORY__, "../../evals/ask")) do
    match Store.load root (System.IO.Path.GetFileName file |> string) with
    | Ok story ->
        let first = { story with Pages = List.truncate 1 story.Pages }
        match first.World.Arc with
        | Some arc ->
            let act = arc.Acts.Head
            let beats = arc.Beats |> List.filter (fun beat -> beat.Act = 1)
            printfn "%s: detail %d, routes %d letters" story.Header.Id (ArcPrompts.detailUser None first.World [] arc act).Length (ArcPrompts.routesUser None first.World [] arc beats).Length
        | None -> ()
    | Error _ -> ()
spread "one setting, one nature not Never" [ for setting in cases<Setting> do for nature in cases<Nature> -> count (fun row -> suits setting row && bears nature row) ]
spread "two settings, one nature not Never" [ for one, other in pairs do for nature in cases<Nature> -> count (fun row -> either one other row && bears nature row) ]
