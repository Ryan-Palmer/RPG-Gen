// Every saved refusal "<hero> has no <thing>" for a weapon word, against the weapons that hero held: was the word the
// kind of a weapon in hand under another name? And how many held weapons have a name without their kind? No model.
//   dotnet fsi spikes/held-word/refusals.fsx <runs folder> <stories folder>
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, stories = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let weaponWords =
    (Srd.weapons |> List.map (fun weapon -> weapon.Name.ToLowerInvariant().Split(' ') |> Array.last)) @ [ "sword"; "axe"; "bow"; "knife"; "blade"; "staff"; "hammer" ]
    |> Set.ofList

let attempt what fallback work =
    try work ()
    with error ->
        eprintfn "skipped %s: %s" what (error.Message.Split('\n')[0])
        fallback

let weaponsOf (world: World) (hero: CharacterId) =
    World.itemsHeldBy hero world
    |> List.choose (fun item -> match item.Kind with Weapon key -> Some(item.Name, Srd.tryWeapon key |> Option.map _.Name |> Option.defaultValue key) | _ -> None)

let ofPages source (pages: Page list) =
    pages
    |> List.sortBy _.Number
    |> List.fold
        (fun (world: World, refusals, renamed) page ->
            let here =
                [ for action in page.Actions do
                      match action.Kind with
                      | Impossible reason ->
                          let found = Regex.Match(reason, @"^.+? has no (.+)$")

                          if found.Success && (Objects.words found.Groups[1].Value |> Set.intersect weaponWords).IsEmpty |> not then
                              source, page.Number, Id.character action.Actor, found.Groups[1].Value, weaponsOf world action.Actor, page.Input,
                              Objects.check world world.Characters[action.Actor] page.Input (Some found.Groups[1].Value)
                      | _ -> () ]

            let odd =
                [ for hero in world.Party do
                      for name, kind in weaponsOf world hero do
                          if (Set.intersect (Objects.words name) (Objects.words kind)).IsEmpty then
                              source, name, kind ]

            Evolve.fold world page.Events, refusals @ here, renamed @ odd |> List.distinct)
        (Evolve.empty, [], [])
    |> fun (_, refusals, renamed) -> refusals, renamed

let all =
    [ for run in Directory.GetDirectories runs do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              match attempt run (Error "") (fun () -> Images.readSet path) with
              | Ok read ->
                  for scenario, seed, pages in read do
                      let source = $"{Path.GetFileName run} {scenario}/{seed}"
                      yield attempt source ([], []) (fun () -> ofPages source pages)
              | Error _ -> ()
      for story in Directory.GetDirectories stories do
          let path = Path.Combine(story, "pages.jsonl")

          if File.Exists path then
              match attempt story (Error "") (fun () -> Jsonl.read<Page> path) with
              | Ok pages -> yield attempt story ([], []) (fun () -> ofPages $"STORY {Path.GetFileName story}" pages)
              | Error _ -> () ]

let refusals = all |> List.collect fst
let renamed = all |> List.collect snd
let distinct = refusals |> List.distinctBy (fun (_, _, hero, word, _, input, _) -> hero, word, input)
printfn "stories %d; refusals of a weapon word %d, different %d, still refused by this build %d" all.Length refusals.Length distinct.Length (distinct |> List.filter (fun (_, _, _, _, _, _, today) -> today.IsSome) |> List.length)

for (word: string, held), ones in distinct |> List.filter (fun (_, _, _, _, _, _, today) -> today.IsSome) |> List.groupBy (fun (_, _, _, word, held, _, _) -> word.ToLowerInvariant(), held |> List.map (fun (name, kind) -> if name = kind then name else $"{name} [{kind}]") |> String.concat ", ") |> List.sortByDescending (snd >> List.length) do
    let source, number, _, _, _, input, _ = ones.Head
    printfn "%3d  \"%s\" | holds %s | %s p%d: %s" ones.Length word held source number input

let names = renamed |> List.countBy (fun (_, name, kind) -> name, kind) |> List.sortByDescending snd
printfn "\nstories in which a hero holds a weapon whose name lacks its kind: %d" (renamed |> List.map (fun (source, _, _) -> source) |> List.distinct |> List.length)
for (name, kind), count in names |> List.truncate 25 do printfn "  %3d  %s [%s]" count name kind
