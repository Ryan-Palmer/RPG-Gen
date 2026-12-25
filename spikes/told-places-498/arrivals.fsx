#load "load.fsx"
open RPGGen.Core
open Load
/// Every time the record moves the party to a place it already has: what the state's lines said of that place by name.
let short (name: string) = name.ToLowerInvariant().Replace("the ", "").Trim()
for story in stories do
    for before, after in List.pairwise story.Pages do
        let a, b = worldAfter story before.Number, worldAfter story after.Number
        if a.PartyLocation <> b.PartyLocation then
            let place = b.Locations[b.PartyLocation]
            let visited = story.Pages |> List.exists (fun p -> p.Number < before.Number && (worldAfter story p.Number).PartyLocation = place.Id)
            let names (text: string) = text.ToLowerInvariant().Contains(short place.Name)
            let lore = a.Lore |> List.filter names
            let facts = a.Facts |> Map.toList |> List.filter (fun (k, v) -> names (k.Replace("-", " ") + " " + v))
            let pages = story.Pages |> List.filter (fun p -> p.Number < after.Number && names p.Narration) |> List.map _.Number
            printfn "%s p%d -> %s known=%b visited=%b lore=%A facts=%A named on %A" story.Key after.Number place.Name (a.Locations.ContainsKey place.Id) visited lore facts pages
