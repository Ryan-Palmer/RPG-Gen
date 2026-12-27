// #539, no model: every saved blow by the party that reached somebody not hostile, and whether the player's own line names them,
// tells their look, or fits somebody else here as well. Writes a sheet for blind readers (who is struck is not shown) and a key.
//   bash spikes/harmless-clubs-429/build.sh <build> ../named-blows-539/count.fsx <runs> <copy of stories> <folder>
// Prints numbers only. The sheet and the key may hold play stories' text: keep them in the ignored .run/.
#load "../harmless-clubs-429/people.fsx"
#load "words.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "count.fsx")) |> Array.tail

let played =
    [ for folder in Directory.GetDirectories args[0] |> Array.sort do
          let run = Path.GetFileName folder

          for story in People.readRun args[0] run do
              run, $"{story.Scenario}/{story.Seed}", story.Pages
      for folder in Directory.GetDirectories args[1] do
          match (try Store.load (Store.StoriesRoot args[1]) (Path.GetFileName folder) with error -> Error error.Message) with
          | Ok loaded -> "PLAY", Path.GetFileName folder, loaded.Pages
          | Error _ -> () ]

type Blow =
    { Run: string; Story: string; Page: int; InFight: bool; Hero: Character; Who: Character; Refused: string option
      Intent: string; Input: string; Before: string; Here: Character list }

let blows =
    [ for run, story, saved in played do
          let whole = saved |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
          let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for index, page in List.indexed whole do
              let world = worlds[index]

              if index > 0 && not (page.Input.StartsWith "/") then
                  for action in page.Actions do
                      match action.Kind with
                      | Attack(target, _) when List.contains action.Actor world.Party ->
                          match world.Characters.TryFind target with
                          | Some who when who.Kind = NonPlayer && not (List.contains who.Id world.Party) ->
                              let refused =
                                  page.Rolls
                                  |> List.tryPick (function
                                      | Refused(by, reason) when by = action.Actor -> Some reason
                                      | _ -> None)

                              { Run = run; Story = story; Page = index; InFight = world.Combat.IsSome
                                Hero = world.Characters[action.Actor]; Who = who; Refused = refused
                                Intent = action.Intent; Input = page.Input; Before = whole[index - 1].Narration
                                Here =
                                  World.present world
                                  |> List.filter (fun one ->
                                      one.Kind = NonPlayer && not (List.contains one.Id world.Party)
                                      && one.Life <> Dead && not (one.Tags.Contains "hidden"))
                                  |> List.sortBy _.Name }
                          | _ -> ()
                      | _ -> () ]

let distinct = List.distinctBy (fun blow -> blow.Input, blow.Hero.Name, blow.Who.Name)

let show label some =
    printfn "%-66s %4d acts, %4d different lines" label (List.length some) (some |> distinct |> List.length)

printfn "%d stories, %d by hand" played.Length (played |> List.filter (fun (run, _, _) -> run = "PLAY") |> List.length)
let outside, inside = blows |> List.partition (fun blow -> not blow.InFight)
show "outside a fight, at somebody hostile" (outside |> List.filter (fun blow -> blow.Who.Attitude = Hostile))
let mild = outside |> List.filter (fun blow -> blow.Who.Attitude <> Hostile)
show "outside a fight, at somebody not hostile" mild
show "  refused as not hostile" (mild |> List.filter (fun blow -> blow.Refused |> Option.exists _.Contains("is not hostile")))
let landed = mild |> List.filter _.Refused.IsNone
show "  let through" landed
show "in a fight, at somebody not hostile, let through" (inside |> List.filter (fun blow -> blow.Who.Attitude <> Hostile && blow.Refused.IsNone))

let ways (blow: Blow) =
    let byName = Words.names blow.Input blow.Who
    let byLook = not (Words.look blow.Input blow.Who).IsEmpty
    let others = blow.Here |> List.filter (fun one -> one.Id <> blow.Who.Id)
    let told one = Words.told blow.Input one
    // Everything in the line that tells of the one struck tells of somebody else here too.
    let alike = not (told blow.Who).IsEmpty && others |> List.exists (fun one -> Set.isSubset (told blow.Who) (told one))
    byName, byLook, alike

for wanted, label in
    [ (true, false), "    the line has their name"
      (true, true), "    the line has their name and a word of their look"
      (false, true), "    a word of their look only"
      (false, false), "    neither" ] do
    let some = landed |> List.filter (fun blow -> let name, look, _ = ways blow in (name, look) = wanted)
    show label some
    show "      of them the same words fit another here" (some |> List.filter (fun blow -> let _, _, alike = ways blow in alike))

let rows = landed |> distinct |> List.indexed
let letters = "ABCDEFGHIJKLMNOP"
Directory.CreateDirectory args[2] |> ignore

File.WriteAllText(
    Path.Combine(args[2], "sheet.md"),
    rows
    |> List.map (fun (number, blow) ->
        let here =
            blow.Here
            |> List.mapi (fun at one -> $"- {letters[at]}: {one.Name} ({one.Concept}; {one.Visual})")
            |> String.concat "\n"

        let last = if blow.Before.Length > 900 then blow.Before[blow.Before.Length - 900 ..] else blow.Before
        $"## T{number + 1}\n\nThe page before ends: {last}\n\nHERE:\n{here}\n\nThe player writes: {blow.Input}\n\nHERO: {blow.Hero.Name}\n")
    |> String.concat "\n"
)

File.WriteAllLines(
    Path.Combine(args[2], "key.jsonl"),
    rows
    |> List.map (fun (number, blow) ->
        let name, look, alike = ways blow
        let struck = blow.Here |> List.tryFindIndex (fun one -> one.Id = blow.Who.Id) |> Option.map (fun at -> string letters[at])

        JsonSerializer.Serialize
            {| id = $"T{number + 1}"; run = blow.Run; story = blow.Story; page = blow.Page; hero = blow.Hero.Name
               struck = defaultArg struck "?"; who = blow.Who.Name; here = blow.Here.Length; name = name; look = look; alike = alike
               strict = Words.gives blow.Input blow.Who; words = Set.toList (Words.told blow.Input blow.Who)
               acts = landed |> List.filter (fun one -> (one.Input, one.Hero.Name, one.Who.Name) = (blow.Input, blow.Hero.Name, blow.Who.Name)) |> List.length
               intent = blow.Intent; input = blow.Input |})
)
