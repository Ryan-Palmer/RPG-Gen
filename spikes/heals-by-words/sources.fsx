// Can code see a healer, or a place or thing that heals, in the saved words of the world before the page?
// dotnet fsi sources.fsx <runs> <out.txt>
#load "saved.fsx"
open System.Text.RegularExpressions
open RPGGen.Core
open Saved

let pages = runs fsi.CommandLineArgs[1]
let words = Regex(@"\b(heal\w*|cur(?:e|es|ing|ative)|medic\w*|physician|surgeon|apothecar\w*|herbal\w*|doctor|nurse|midwife|bone.?setter|leech|restor\w*|mend\w*|poultice\w*|salve\w*|remed\w*)\b", RegexOptions.IgnoreCase)
let hurt (world: World) = world.Party |> List.exists (fun who -> let hp = world.Characters[who].Hp in hp.Current < hp.Max)
let here (saved: Saved) =
    let world = saved.Before
    [ for person in world.Characters.Values do
          if person.Location = world.PartyLocation && not (List.contains person.Id world.Party) && person.Life <> Dead then
              "person", person.Name, person.Concept + " / " + person.Description
      match world.Locations.TryFind world.PartyLocation with
      | Some place -> "place", place.Name, place.Description + " / " + String.concat ", " place.Tags
      | None -> ()
      for item in world.Items.Values do
          let near = Denials.restsAt world Set.empty (Id.item item.Id) = Some world.PartyLocation || (Denials.holderOf world Set.empty (Id.item item.Id)).IsSome
          if near && not (item.Tags.Contains "destroyed") then "item", item.Name, item.Description ]
let hurtPages = pages |> List.filter (fun saved -> hurt saved.Before)
let all = hurtPages |> List.collect (fun saved -> here saved |> List.map (fun source -> saved, source))
printfn $"pages {pages.Length}, with a hurt hero {hurtPages.Length}"
let hit (kind, name, text: string) = words.IsMatch(name + " " + text)
for kind in [ "person"; "place"; "item" ] do
    let some = all |> List.filter (fun (_, (this, _, _)) -> this = kind)
    let found = some |> List.filter (snd >> hit)
    printfn $"{kind}: {some |> List.distinctBy snd |> List.length} different, {found |> List.distinctBy snd |> List.length} with a word of healing, on {found |> List.distinctBy fst |> List.length} pages"
System.IO.File.WriteAllLines(fsi.CommandLineArgs[2],
    all |> List.map snd |> List.filter hit |> List.countBy (fun (kind, name, text) -> kind, name, text) |> List.sort |> List.map (fun ((kind, name, text), count) -> $"{kind} {count} | {name} | {text}"))
printfn "\nloose Heals whose reason names a person here before the page:"
for saved in pages do
    for op in accepted saved.Page do
        match op with
        | Heal(who, why, _) when List.contains who saved.Before.Party ->
            for person in saved.Before.Characters.Values do
                if not (List.contains person.Id saved.Before.Party) && person.Location = saved.Before.PartyLocation && Cues.namesSomeone person.Name (Id.character person.Id) why then
                    printfn $"{person.Name} | {person.Concept} | {person.Attitude}"
        | _ -> ()
