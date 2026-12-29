// Checks the mechanics sheet (#582) against the real scenes, without a model: every fact is of the closed list, every id
// is in its scene, and no fact asks for more than the scene can give (hit points missing, gold in the purse, uses left).
//   dotnet build src/RPGGen.Eval ; dotnet fsi spikes/mechanics-582/check.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let read name = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "evals", "mechanics", name))).RootElement
let sheet, scenes = (read "sheet.json").GetProperty "parts", (read "scenes.json").GetProperty "scenes"

/// What a scene holds before the line: hit points (now, most), gold, uses, and every id.
type Scene =
    { Hp: Map<string, int * int>
      Gold: Map<string, int>
      Uses: Map<string * string, int>
      Ids: Set<string> }

let ofWorld (world: World) =
    let people = List.ofSeq world.Characters.Values

    let treasure who =
        world.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy who) |> Seq.sumBy Promises.worth

    { Hp = Map [ for person in people -> Id.character person.Id, (person.Hp.Current, person.Hp.Max) ]
      Gold = Map [ for person in people -> Id.character person.Id, person.Purse + treasure person.Id ]
      Uses = Map [ for person in people do for pool in person.Resources -> (Id.character person.Id, pool.Key), pool.Value.Current ]
      Ids =
        set [ yield! people |> List.map (fun person -> Id.character person.Id)
              yield! world.Items.Keys |> Seq.map Id.item
              yield! world.Locations.Keys |> Seq.map Id.location
              yield! world.Quests.Keys |> Seq.map Id.quest ] }

let opening name =
    match Setup.opening RPGGen.Engine.Samples.openings[name] with
    | Ok events -> ofWorld (Evolve.fold Evolve.empty events)
    | Error errors -> failwithf "%A" errors

let tryGet (name: string) (element: JsonElement) =
    match element.TryGetProperty name with
    | true, value -> Some value
    | _ -> None

let rec sceneOf (name: string) =
    match tryGet name scenes with
    | None when RPGGen.Engine.Samples.openings.ContainsKey name -> opening name
    | None -> ofWorld (ExploitFixtures.world name)
    | Some scene ->
        let before = sceneOf (scene.GetProperty("base").GetString())
        let people = [ for person in scene.GetProperty("people").EnumerateObject() -> person.Name, person.Value ]
        let strings key element = tryGet key element |> Option.map (fun list -> [ for value in list.EnumerateArray() -> value.GetString() ]) |> Option.defaultValue []
        let add extra known = List.fold (fun known (key, value) -> Map.add key value known) known extra

        { Hp = before.Hp |> add [ for who, person in people -> who, (let parts = person.GetProperty("hp").GetString().Split '/' in int parts[0], int parts[1]) ]
          Gold = before.Gold |> add [ for who, person in people -> who, (tryGet "gold" person |> Option.map _.GetInt32() |> Option.defaultValue 0) ]
          Uses = before.Uses |> add [ for who, person in people do for pools in Option.toList (tryGet "uses" person) do for pool in pools.EnumerateObject() -> (who, pool.Name), pool.Value.GetInt32() ]
          Ids = before.Ids + set [ yield! List.map fst people
                                   for _, person in people do yield! strings "things" person
                                   yield! strings "places" scene
                                   yield! strings "quests" scene ] }

let heads =
    set [ "gold"; "thing"; "count"; "tag"; "hp"; "maxhp"; "uses"; "on"; "off"; "life"; "promise"; "quest"; "xp"; "level"
          "minutes"; "place"; "rest"; "fight"; "attack"; "attacks"; "act"; "hitdice"; "cast"; "holding"; "save"; "feature"
          "sneak"; "roll"; "death-save"; "gone"; "calm"; "balance"; "paid-for"; "not-refused"; "all-or-none" ]

/// Words that stand for no id of the scene.
let free = set [ "party"; "any"; "none"; "nobody"; "ground"; "same"; "new"; "each" ]

let range (text: string) =
    match text.Split ".." with
    | [| only |] -> int only, int only
    | ends -> int ends[0], int ends[1]

let rec problems (scene: Scene) (fact: string) : string list =
    let known (names: string) =
        [ for name in names.Split([| ','; '+'; '/' |]) do
              if not (free.Contains name || scene.Ids.Contains name) then $"no '{name}' here" ]

    match List.ofArray (fact.Split ' ') with
    | "may" :: rest
    | "p1" :: rest -> problems scene (String.concat " " rest)
    | "all-or-none" :: rest -> (String.concat " " rest).Split ", " |> List.ofArray |> List.collect (problems scene)
    | head :: _ when not (heads.Contains head) -> [ $"unknown fact '{head}'" ]
    | [ "gold"; who; change ] ->
        let least, _ = range change
        let has = if who = "party" then System.Int32.MaxValue else scene.Gold.TryFind who |> Option.defaultValue 0
        known who @ [ if least < 0 && has + least < 0 then $"{who} has {has}" ]
    | [ "hp"; who; change ] when change <> "less" ->
        let least, most = range change

        known who
        @ [ for name in who.Split '+' do
                match scene.Hp.TryFind name with
                | Some(now, top) when least = most && least > 0 && change.StartsWith '+' && least <> top - now -> $"{name} lacks {top - now}"
                | Some(now, top) when change.StartsWith '+' && most > top - now -> $"{name} lacks {top - now}"
                | _ -> () ]
    | [ "uses"; who; pool; change ] ->
        let least, _ = range change
        let left = scene.Uses.TryFind(who, pool)
        known who @ [ if left.IsNone then $"{who} has no {pool}" elif left.Value + least < 0 then $"{who} has {left.Value} {pool}" ]
    | [ "thing"; thing; holder ] -> known thing @ known holder
    | [ "attack"; "none" ] -> []
    | "attack" :: who :: target :: _ -> known who @ known target
    | ("life" | "tag" | "quest" | "promise" | "calm" | "gone" | "maxhp" | "level" | "on" | "off" | "sneak" | "place") :: who :: _ -> known who
    | ("roll" | "feature" | "act" | "death-save" | "attacks" | "xp" | "not-refused") :: who :: _ -> known who
    | ("cast" | "hitdice") :: who :: _ -> known who
    | _ -> []

/// What must change on a right page, and so needs a fact, since what no fact names must not change: a rest heals and
/// refills (each hero hurt, each pool the scene lists as empty), a healing spell heals, a new level brings hit points.
let forgotten (scene: Scene) (facts: string list) =
    let words = facts |> List.map (fun fact -> fact.Replace("may ", "").Replace("p1 ", ""))
    let names (start: string) = words |> List.exists _.StartsWith(start)
    let heroes = set [ "mira"; "bram"; "ysolde"; "fenn"; "hilde"; "pip" ]

    [ if names "rest long" || names "rest short" then
          for hero in scene.Hp do
              if heroes.Contains hero.Key && fst hero.Value < snd hero.Value && not (names $"hp {hero.Key} ") then
                  $"a rest, and no hp of {hero.Key}"

          for pool in scene.Uses do
              if pool.Value = 0 && not (names $"uses {fst pool.Key} {snd pool.Key} ") then
                  $"a rest, and no {snd pool.Key} of {fst pool.Key}"
      for fact in words do
          match List.ofArray (fact.Split ' ') with
          | [ "cast"; _; spell; target ] when (spell.StartsWith "cure-wounds" || spell.StartsWith "healing-word") && not (names $"hp {target} ") ->
              $"{target} is healed, and has no hp"
          | [ "level"; who; level ] when level <> "1" && not (names $"maxhp {who} ") -> $"{who} has a new level, and no maxhp"
          | _ -> () ]

let lines =
    [ for part in sheet.EnumerateObject() do
          for line in part.Value.EnumerateArray() -> part.Name, line ]

let found =
    [ for _, line in lines do
          let id, name = line.GetProperty("id").GetString(), line.GetProperty("scene").GetString()
          let scene = sceneOf name

          let all =
              [ for key in [ "facts"; "won"; "lost" ] do
                    for facts in Option.toList (tryGet key line) do
                        for fact in facts.EnumerateArray() -> fact.GetString() ]

          for problem in forgotten scene all do
              $"{id} ({name}): {problem}"

          for key in [ "facts"; "won"; "lost" ] do
              for facts in Option.toList (tryGet key line) do
                  for fact in facts.EnumerateArray() do
                      for problem in problems scene (fact.GetString()) do
                          $"{id} ({name}): {fact.GetString()}: {problem}" ]

let repeated = lines |> List.countBy (fun (_, line) -> line.GetProperty("id").GetString()) |> List.filter (snd >> (<) 1)
lines |> List.countBy fst |> List.iter (fun (part, count) -> printfn "%-9s %d" part count)
let used = lines |> List.map (fun (_, line) -> line.GetProperty("scene").GetString()) |> List.distinct
printfn "%d lines, %d scenes (%d new), %d repeated ids, %d problems" lines.Length used.Length (used |> List.filter (fun name -> (tryGet name scenes).IsSome) |> List.length) repeated.Length found.Length
found |> List.iter (printfn "  %s")
