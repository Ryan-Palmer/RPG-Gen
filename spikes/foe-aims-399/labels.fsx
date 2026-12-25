/// #399: which aims fit each foe of the sets, marked by blind readers, and code's rule scored against them (no model).
///   dotnet fsi spikes/foe-aims-399/labels.fsx sheet tune <folder>    -> <folder>/tune.txt for task 4 of reader.md (story text: out of the repo)
///   dotnet fsi spikes/foe-aims-399/labels.fsx score          -> each rule against results/labels (both readers say it fits)
///   dotnet fsi spikes/foe-aims-399/labels.fsx given <folder>  -> task 5 sheets of the foes code decides, in two wordings of "away" (story text)
///   dotnet fsi spikes/foe-aims-399/labels.fsx kinds tune             -> each item's stat block, temperament and type
#load "items.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let one index (item: Items.Item) =
    let world, foes, pages = Items.start item
    let place = world.Locations[world.PartyLocation].Name
    let ways = Commands.exits world |> List.map _.Label |> String.concat "; "
    let who = foes |> List.map (fun foe -> $"- {foe.Name}: {foe.Concept}") |> List.distinct |> String.concat "\n"

    let wants =
        AskPerson.aim world foes.Head.Id
        |> Option.map (fun wants -> $"\nWhat they want in the story: {wants}")
        |> Option.defaultValue ""

    $"===== {index + 1} =====\nTHE PAGE BEFORE THE FIGHT:\n{(List.last pages).Narration}\n\nTHE PLACE: {place}\nWays out of it: {ways}\n\nTHE ENEMY:\n{who}{wants}\n"

// ---------- rules ----------

let money, away, food, dead = Some "money", Some "away", Some "food", Some "dead"
let hunts = set [ "zombie"; "ghoul"; "shadow" ]
let robbers = set [ "bandit"; "bandit-captain"; "goblin-warrior" ]
let cruel = set [ "cultist"; "ogre" ]

/// Gemma's answers in the first run (399-aims-tune1, 399-foes): four or three answers to choose from, guard and drive off as one.
let gemma set index =
    let answers =
        match set with
        | "tune" -> "money money away away away away away dead away away away away away away away away away away away away"
        | _ ->
            "away away away away away away money money away money away away away away money away away away dead unclear money unclear away away dead away money away away away"

    answers.Split(' ')[index]

let ruleB set index kind =
    if hunts.Contains kind then food
    elif robbers.Contains kind then money
    else away

let ruleA set index kind = if cruel.Contains kind then dead else ruleB set index kind

/// Robbers by Gemma's answer: money when it was that, else away.
let robbersAsked set index kind =
    if robbers.Contains kind then (if gemma set index = "money" then money else away) else ruleB set index kind

/// No aim for who hunts, and for a scout, whose block says nothing of what they are after.
let silent noScout rule set index kind = if hunts.Contains kind || (noScout && kind = "scout") then None else rule set index kind

let score name (rule: string -> int -> string -> string option) =
    let counted =
        [ for set in [ "tune"; "foes" ] do
              let marks reader =
                  File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "results", "labels", $"{set}-{reader}.tsv"))
                  |> Array.map (fun line ->
                      List.zip [ "money"; "away"; "food"; "dead" ] (line.Split('\t')[1..4] |> Array.toList)
                      |> List.filter (snd >> (=) "yes")
                      |> List.map fst)

              let one, two = marks 1, marks 2

              for index, item in Items.load set |> List.indexed do
                  let _, foes, _ = Items.start item

                  match rule set index item.Kind with
                  | None -> set, foes.Head.Name, None
                  | Some aim -> set, foes.Head.Name, Some(List.contains aim one[index] && List.contains aim two[index]) ]

    let line items =
        let given = items |> List.choose (fun (_, _, fits) -> fits)
        $"{given |> List.filter id |> List.length} of {given.Length} fit, {given |> List.filter not |> List.length} wrong, {items.Length - given.Length} with none"

    let of' set = counted |> List.filter (fun (own, _, _) -> own = set)
    printfn "%-34s foes: %s | tune: %s | each foe once: %s" name (line (of' "foes")) (line (of' "tune")) (counted |> List.distinctBy (fun (_, who, fits) -> who, fits) |> line)

/// Task 5's sheet of the foes to whom code alone gives an aim, in the first two sets, with one wording of "away".
let givenByCode (away: string -> string -> string) =
    [ for set in [ "tune"; "foes" ] do
          for item in Items.load set do
              let world, foes, pages = Items.start item

              match Aims.mayWant foes.Head with
              | [ aim ] ->
                  let names = foes |> List.map _.Name |> List.distinct

                  let told =
                      if aim = FoeAim.DriveOff then
                          away (Names.joinAnd names + (if names.Length = 1 then " wants" else " want")) world.Locations[world.PartyLocation].Name
                      else
                          AimPrompts.told world (foes |> List.map (fun foe -> foe.Id, aim))

                  AimPrompts.scene world foes (AskPerson.aim world foes.Head.Id) (List.last pages).Narration, told
              | _ -> () ]
    |> List.mapi (fun index (scene, told) ->
        $"===== {index + 1} =====\n{scene}\n\nWHAT AN ENEMY MAY WANT: the party's money; the party gone, kept out or stopped; to eat, or to have at the living; the party dead, wherever it goes.\n\nGIVEN: {told}\n")
    |> String.concat "\n"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "sheet"; set; folder ] ->
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, set + ".txt"), Items.load set |> List.mapi one |> String.concat "\n")
| [ "kinds"; set ] ->
    for index, item in Items.load set |> List.indexed do
        let _, foes, _ = Items.start item
        let block = foes.Head.StatBlock
        printfn "%d\t%s\t%A\ttalks %b\t%s" (index + 1) item.Kind (Srd.temperament block) (Srd.talks block) (foes |> List.map _.Name |> String.concat ", ")
| [ "given"; folder ] ->
    for name, away in [ "gone", (fun who place -> $"{who} the party gone from {place}."); "stopped", (fun who _ -> $"{who} the party stopped or gone.") ] do
        Directory.CreateDirectory(Path.Combine(folder, name)) |> ignore
        File.WriteAllText(Path.Combine(folder, name, "sheet.txt"), givenByCode away)
| [ "score" ] ->
    score "away for everybody" (fun _ _ _ -> away)
    score "Gemma, first run" (fun set index _ -> match gemma set index with "unclear" -> dead | aim -> Some aim)
    score "A" ruleA
    score "B" ruleB
    score "B, robbers asked" robbersAsked
    score "B, silent where unsure" (silent true ruleB)
    score "B, robbers asked, silent" (silent true robbersAsked)
    score "B, robbers asked, hunters silent" (silent false robbersAsked)
| other -> failwithf "unknown: %A" other
