// #500: the searches and questions of the rehearsal's six stories: the dice, what stood ready in the state, what was given.
//   dotnet fsi spikes/won-looks-500/rows.fsx <out.md>      (no model)
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let runs = [ "20261225-144023-rehearsal-bell"; "20261225-152554-rehearsal-greyhollow"; "20261225-160514-rehearsal-compass" ]

let asks =
    Regex(@"\?|\b(look|search|examin|inspect|study|read|check|investigat|scan|survey|peer|listen|watch|ask|question|trace|follow|feel|sniff|track|find)\w*", RegexOptions.IgnoreCase)

let flat (text: string) = text.ReplaceLineEndings " "

let kindOf (page: Page) (world: World) =
    let rolled test =
        page.Rolls
        |> List.exists (function
            | Checked(who, kind, _, _, _) -> List.contains who world.Party && test kind
            | _ -> false)

    if rolled (fun kind -> kind = SkillCheck Perception || kind = SkillCheck Investigation) then "LOOK"
    elif rolled (fun kind -> List.contains kind [ SkillCheck Insight; SkillCheck Persuasion; SkillCheck Intimidation; SkillCheck Deception ]) then "TALK"
    elif rolled (fun _ -> true) then "OTHER"
    else "NO ROLL"

let lines =
    [ for run in runs do
          for scenario, story, pages in
              Images.readSet $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" |> Result.defaultWith (fun error -> failwithf "%A" error) do
              let worlds = Pacing.worldsOf pages

              for number in 1 .. pages.Length - 1 do
                  let page, world = pages[number], worlds[number - 1]

                  if page.Round.IsNone && world.Combat.IsNone && (kindOf page world <> "NO ROLL" || asks.IsMatch page.Input) then
                      let name id = world.Characters |> Map.tryFind id |> Option.map _.Name |> Option.defaultValue (string id)
                      let place = world.Locations[world.PartyLocation]

                      yield $"\n## {scenario} s{story} p{number} {kindOf page world}  @ {place.Name}"
                      yield $"INPUT: {page.Input}"

                      for roll in page.Rolls do
                          match roll with
                          | Checked(who, kind, dc, roll, success) ->
                              let skill = (string kind).Replace("SkillCheck ", "")
                              let result = if success then "WON" else "lost"
                              yield $"ROLL: {name who} {skill} {roll.Total} against {dc}: {result}"
                          | _ -> ()

                      yield $"CLUES READY: {Notebook.cluesOnOffer world number |> List.map (fun (_, clue) -> clue.Text)}"
                      yield $"EARNED, WAITING: {Notebook.waiting world}"
                      yield $"""THINGS: {World.itemsAt world.PartyLocation world |> List.map _.Name |> String.concat "; "}"""

                      let there =
                          [ for person in world.Characters.Values do
                                if person.Location = world.PartyLocation && not (List.contains person.Id world.Party) then person.Name ]

                      yield $"""PEOPLE: {String.concat "; " there}   EXITS: {place.Exits |> List.map (fun way -> string way.Label) |> String.concat "; "}"""
                      yield $"BEAT: {page.Beat}"

                      let opName (op: Op) =
                          let words = (string op).Split([| ' '; '\n' |])
                          words[0]

                      let kinds = page.Requested |> List.map opName |> String.concat ", "
                      yield $"OPS: {kinds}"
                      yield $"PAGE: {flat page.Narration}" ]

File.WriteAllLines(fsi.CommandLineArgs[1], lines)
printfn "%d pages" (lines |> List.filter (fun line -> line.StartsWith "\n##") |> List.length)
