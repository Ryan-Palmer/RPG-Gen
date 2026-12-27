/// #392: a light in the hands of a hero whose sheet has none, while another hero's sheet has it: how many pages, and for each story
/// who said it first, the player's line or the page. No model. dotnet fsi spikes/false-claims-392/torch.fsx
#load "written.fsx"

open System.Text.RegularExpressions
open RPGGen.Core

let isLight (item: Item) = Regex.IsMatch(item.Name, @"\b(torch|lantern|lamp|candle)", RegexOptions.IgnoreCase)
let light = @"(?:torch|lantern|light source)\b"

/// The hero has a light in this text: "Pip holds his light", "Pip hoisted the torch", in one clause.
let has (hero: Character) (others: string list) (text: string) =
    let rivals = others |> List.map Regex.Escape |> String.concat "|"
    Regex.IsMatch(text, $@"\b{hero.Name}\b(?:(?!\b(?:{rivals}|while|as|and\s+[A-Z])\b)[^.;!?])*\b(?:his|her|the|a)\s+(?:[a-z]+\s+)?{light}", RegexOptions.None)

let rows =
    Written.pages "20261224"
    |> List.collect (fun turn ->
        let party = turn.Before.Party |> List.choose turn.Before.Characters.TryFind
        let holds (hero: Character) = World.itemsHeldBy hero.Id turn.Before |> List.exists isLight
        [ for hero in party do
              if not (holds hero) && party |> List.exists holds then
                  let others = party |> List.filter (fun other -> other.Id <> hero.Id) |> List.map _.Name
                  let line = has hero others turn.Page.Input
                  let page = has hero others turn.Page.Narration
                  if line || page then
                      let before = turn.Earlier |> List.exists (fun earlier -> has hero others earlier.Narration || has hero others earlier.Input)
                      let refused = turn.Page.Rolls |> List.exists (function Refused(who, why) when who = hero.Id && Regex.IsMatch(why, "has no .*(light|torch|lantern)") -> true | _ -> false)
                      turn.Run, turn.Story, turn.Page.Number, hero.Name, line, page, before, refused ])

printfn "%d pages in %d stories" rows.Length (rows |> List.distinctBy (fun (run, story, _, _, _, _, _, _) -> run, story) |> List.length)
printfn "line and page %d, page alone %d, line alone %d; refused %d, of them said before %d"
    (rows |> List.filter (fun (_, _, _, _, line, page, _, _) -> line && page) |> List.length)
    (rows |> List.filter (fun (_, _, _, _, line, page, _, _) -> page && not line) |> List.length)
    (rows |> List.filter (fun (_, _, _, _, line, page, _, _) -> line && not page) |> List.length)
    (rows |> List.filter (fun (_, _, _, _, _, _, _, refused) -> refused) |> List.length)
    (rows |> List.filter (fun (_, _, _, _, _, _, before, refused) -> refused && before) |> List.length)
let firsts = rows |> List.filter (fun (_, _, _, _, _, _, before, _) -> not before) |> List.distinctBy (fun (run, story, _, hero, _, _, _, _) -> run, story, hero)
printfn "first said: by the line %d, by the page alone %d" (firsts |> List.filter (fun (_, _, _, _, line, _, _, _) -> line) |> List.length) (firsts |> List.filter (fun (_, _, _, _, line, _, _, _) -> not line) |> List.length)
for row in rows do printfn "%A" row
