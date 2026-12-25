/// #399, over every saved story run, no model and no story text: what became of the foes that ran from a fight (does the party
/// go after them?), and what a fallen hero had that a robber could take. dotnet fsi spikes/foe-aims-399/after.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let talks (character: Character) = character.StatBlock |> Option.bind Srd.tryStatBlock |> Option.exists _.Talks

let stories =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.map (fun folder -> Path.Combine(folder, "pages.jsonl"))
    |> List.filter File.Exists
    |> List.collect (fun file ->
        match (try Images.readSet file with _ -> Error "unreadable") with
        | Ok stories -> stories |> List.map (fun (_, _, pages) -> pages)
        | Error _ -> [])

let walked (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    List.zip3 (List.truncate pages.Length worlds) (List.tail worlds) pages

let keyOf (page: Page) = page.Input + string (page.Narration.GetHashCode())

// ---------- foes that ran ----------

type Ran =
    { Key: string
      PagesAfter: int
      /// The way they took is one the players can see.
      Seen: bool
      Together: int option
      FoughtAgain: bool
      Dead: bool }

let ran =
    [ for pages in stories do
          let rows = walked pages

          for index, (before, _, page) in List.indexed rows do
              let events = Evolve.pageEvents page

              for who in events |> List.choose (function CombatantLeft(who, LeftHow.Fled) -> Some who | _ -> None) do
                  let later = rows |> List.skip (index + 1)
                  let toward = events |> List.tryPick (function CharacterMoved(id, place) when id = who -> Some place | _ -> None)
                  let isWith (world: World) = world.Characters[who].Location = world.PartyLocation

                  { Key = keyOf page + string who
                    PagesAfter = later.Length
                    Seen = toward |> Option.exists (fun place -> Commands.exits before |> List.exists (fun exit -> exit.To = place))
                    Together = later |> List.tryFindIndex (fun (_, after, _) -> isWith after) |> Option.map ((+) 1)
                    FoughtAgain =
                      later |> List.exists (fun (_, after, _) -> after.Combat |> Option.exists (fun fight -> fight.Order |> List.exists (fun one -> one.Id = who)))
                    Dead = later |> List.exists (fun (_, after, _) -> after.Characters[who].Life = Dead) } ]
    |> List.distinctBy _.Key

let count test = ran |> List.filter test |> List.length
printfn "%d foes ran; by a way the players can see %d; the story went on at least one page %d, at least four %d" ran.Length (count _.Seen) (count (fun one -> one.PagesAfter > 0)) (count (fun one -> one.PagesAfter >= 4))
printfn "with the party again %d (within four pages %d); in a fight with it again %d; dead later %d" (count _.Together.IsSome) (count (fun one -> one.Together |> Option.exists ((>=) 4))) (count _.FoughtAgain) (count _.Dead)

// ---------- what the fallen had ----------

/// One name for a fight in every copy of its story: the page that it started on, or the next one kept.
let fightKey (pages: Page list) (fight: Combat) =
    pages |> List.tryFind (fun page -> page.Number >= fight.StartedOnPage) |> Option.map keyOf |> Option.defaultValue ""

type Fell =
    { FellKey: string
      Fight: string
      Block: string
      Robber: bool
      /// That robber is hurt to half, or alone.
      Pressed: bool
      Hurt: bool
      Gold: int }

let fell =
    [ for pages in stories do
          for before, after, page in walked pages do
              match after.Combat with
              | Some fight when page.Round.IsSome && not (CombatOrders.standingOn after fight PartySide).IsEmpty ->
                  let foes = CombatOrders.standingOn after fight FoeSide |> List.map (fun one -> after.Characters[one.Id]) |> List.filter talks

                  // The one that `Aims.given` would choose, of all that stood in the fight.
                  let robber =
                      fight.Order
                      |> List.filter (fun one -> one.Side = FoeSide)
                      |> List.map (fun one -> one.Id, FoeAim.Rob)
                      |> Aims.given after
                      |> List.tryPick (function
                          | FoeAimed(foe, FoeAim.Rob) -> Some foe
                          | _ -> None)

                  for hero in World.heroes after do
                      if hero.Life = Down && before.Characters[hero.Id].Life = Alive && not foes.IsEmpty then
                          { FellKey = keyOf page + string hero.Id
                            Fight = fightKey pages fight
                            Block = foes.Head.StatBlock |> Option.defaultValue ""
                            Robber = foes |> List.exists (fun foe -> Some foe.Id = robber)
                            Pressed =
                              robber
                              |> Option.exists (fun one ->
                                  let robber = after.Characters[one]
                                  robber.Hp.Current * 2 <= robber.Hp.Max || (CombatOrders.standingOn after fight FoeSide).Length = 1)
                            Hurt = robber |> Option.exists (fun one -> after.Characters[one].Hp.Current * 2 <= after.Characters[one].Hp.Max)
                            Gold = hero.Purse }
              | _ -> () ]
    |> List.distinctBy _.FellKey

let having test = fell |> List.filter test |> List.length
let gold = fell |> List.map _.Gold |> List.filter ((<) 0) |> List.sort
printfn "\n%d times a hero fell while another stood and a talking foe was up" fell.Length
printfn "gold %d (median %d)" gold.Length gold[gold.Length / 2]
fell |> List.countBy _.Block |> List.sortByDescending snd |> List.iter (fun (block, times) -> printf "%s %d (%A); " block times (Srd.temperament (Some block)))
printfn ""

// ---------- how many fights that is ----------

let fights =
    [ for pages in stories do
          for _, after, page in walked pages do
              match after.Combat with
              | Some fight ->
                  let foes = fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map (fun one -> after.Characters[one.Id])
                  fightKey pages fight, foes |> List.exists (fun foe -> Aims.mayWant foe |> List.exists _.IsRob), keyOf (List.last pages)
              | None -> () ]
    |> List.groupBy (fun (key, _, _) -> key)
    |> List.map (fun (key, rows) -> key, rows |> List.exists (fun (_, robber, _) -> robber), rows |> List.head |> fun (_, _, story) -> story)

let chances = fell |> List.filter _.Robber |> List.map _.Fight |> Set.ofList
let robbable = fights |> List.filter (fun (key, _, _) -> chances.Contains key)
printfn "\n%d fights; with a foe who lives by robbing %d; a hero falls there with such a foe up and another hero standing in %d" fights.Length (fights |> List.filter (fun (_, robber, _) -> robber) |> List.length) robbable.Length

let fightsWhere test = fell |> List.filter (fun one -> one.Robber && test one) |> List.map _.Fight |> List.distinct |> List.length
printfn "of those: the robber hurt to half in %d, hurt or alone in %d" (fightsWhere _.Hurt) (fightsWhere _.Pressed)
