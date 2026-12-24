// #442, no model: what a commoner would fight with by the design's rule, over the people of saved runs, and what becomes
// of the clubs already handed out.  bash spikes/harmless-clubs-429/build.sh <build> ../own-things-442/count.fsx <runs> <since> <out.tsv>
#load "../harmless-clubs-429/people.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "count.fsx")) |> Array.tail
let runs, since, out = args[0], args[1], args[2]

/// A draft: the words for the work in a name or concept, and the thing.
let work =
    [ "gondoliers?|boatm[ae]n|ferrym[ae]n|ferrywoman|rowers?|oarsm[ae]n", "Oar"
      "fisherm[ae]n|fisherwom[ae]n|fishers?|anglers?", "Boat Hook"
      "fishmongers?|fishwife|fishwives|butchers?", "Mallet"
      "dockworkers?|dockhands?|dockers?|stevedores?|porters?|labou?rers?", "Crowbar"
      "smugglers?|sailors?|seam[ae]n|deckhands?", "Belaying Pin"
      "thugs?|enforcers?|thief|thieves|cutthroats?|ruffians?|debt.collectors?", "Cosh"
      "scavengers?|beachcombers?", "Driftwood Plank"
      "bakers?", "Rolling Pin"
      "cooks?", "Ladle"
      "innkeepers?|barkeeps?|tavern.?keepers?|bartenders?|brewers?|coopers?|carpenters?|(stone)?masons?", "Mallet"
      "(black)?smiths?", "Hammer"
      "farmers?|farmhands?", "Hay Fork"
      "miners?", "Pick Handle"
      "woodcutters?|lumberjacks?", "Axe Handle"
      "shepherds?|goatherds?|drovers?", "Crook"
      "hermits?|pilgrims?|elders?|beggars?", "Walking Stick"
      "priests?|priestess|acolytes?|monks?|nuns?|sacristans?|sextons?", "Candlestick"
      "clerks?|scribes?|merchants?|traders?|scholars?", "Heavy Ledger"
      "herbalists?|apothecar(y|ies)|healers?", "Pestle"
      "grave.?diggers?", "Shovel"
      "watchm[ae]n|lamplighters?|lighthouse keepers?|keepers?", "Lantern Pole" ]

let blunt = "oars?|staff|stick|crowbar|gaff|hook|hammer|mallet|cudgel|club|pole|shovel|spade|axe|poker|cane|crook|plank|ladle|pan|pot"
let isIn (words: string) (text: string) = Regex.IsMatch(text, $@"\b({words})\b", RegexOptions.IgnoreCase)
/// Not Dart, Sling, Net and such: "eyes that dart" is no weapon.
let weapons = Srd.weapons |> List.map _.Name |> List.filter (fun name -> not (List.contains name [ "Dart"; "Sling"; "Net"; "Pistol"; "Musket"; "Whip"; "Lance" ]))

let choose (person: Character) (carried: string list) =
    let look = weapons |> List.tryFind (fun name -> isIn (Regex.Escape name) person.Visual)
    let has = carried |> List.tryFind (fun name -> isIn blunt (name.Replace('-', ' ')))
    // the first trade that the words name, not the first in the table
    let trade =
        work
        |> List.choose (fun (words, thing) ->
            let found = Regex.Match($"{person.Name}, {person.Concept}", $@"\b({words})\b", RegexOptions.IgnoreCase)
            if found.Success then Some(found.Index, thing, found.Value) else None)
        |> List.sort
        |> List.tryHead

    match look, (if isIn "cudgel" person.Visual then Some "Cudgel" else None), has, trade with
    | Some name, _, _, _ | None, Some name, _, _ -> "look", name, ""
    | _, _, Some name, _ -> "carried", name, ""
    | _, _, _, Some(_, thing, word) -> "work", thing, word
    | _ -> "bare hands", "", ""

let mutable issued, kept = 0, Map.empty<string, int>
let people =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder

          if run >= since then
              for story in People.readRun runs run do
                  let events = story.Pages |> List.collect Evolve.pageEvents
                  let fighters =
                      events |> List.collect (function
                          | FightBegan fight -> fight.Order |> List.map _.Id
                          | CombatantJoined joiner -> [ joiner.Id ]
                          | _ -> []) |> Set.ofList
                  let world = Evolve.fold Evolve.empty events
                  // the club that came with each commoner: right behind their own creation
                  for (index, event) in List.indexed events do
                      match event with
                      | CharacterCreated person when person.StatBlock = Some "commoner" ->
                          let carried = World.itemsHeldBy person.Id world |> List.filter (fun item -> not item.Kind.IsWeapon) |> List.map _.Name
                          yield (world.Characters.TryFind person.Id |> Option.defaultValue person), fighters.Contains person.Id, carried

                          match events |> List.skip (index + 1) |> List.truncate 2 with
                          | [ ItemCreated club; Equipped(_, id) ] when club.Name = "Club" && club.Description = "" && club.Holder = HeldBy person.Id && id = club.Id ->
                              issued <- issued + 1
                              let token = Json.serialize club.Id
                              let later = events |> List.skip (index + 3) |> List.exists (fun event -> not event.IsItemCreated && (Json.serialize event).Contains token)
                              let reason =
                                  if later then "a later event names it"
                                  elif fighters.Contains person.Id then "its holder has fought"
                                  elif isIn "club|cudgel" (let last = world.Characters[person.Id] in $"{last.Visual} {last.Description}") then "in the look"
                                  else "goes"
                              kept <- kept.Add(reason, 1 + (kept.TryFind reason |> Option.defaultValue 0))
                          | _ -> ()
                      | _ -> () ]

let report name rows =
    let rows = rows |> List.distinctBy (fun (person: Character, _, _) -> person.Name, person.Concept)
    printfn "%s: %d different people; %A" name rows.Length (rows |> List.countBy (fun (person, _, carried) -> let from, _, _ = choose person carried in from))

report "all" people
report "in a fight" (people |> List.filter (fun (_, fights, _) -> fights))
printfn "clubs handed out: %d; %A" issued (Map.toList kept)

File.WriteAllLines(out, people |> List.distinctBy (fun (person, _, _) -> person.Name, person.Concept) |> List.map (fun (person, fights, carried) ->
    let from, thing, word = choose person carried
    $"{fights}\t{from}\t{thing}\t{word}\t{person.Name}\t{person.Concept}"))
