// A spell that the acting hero knows, named in the player's words and never cast on the page: what its acts were instead. No model.
//   dotnet fsi spikes/spells-by-name/count.fsx <folder of runs or stories> <since, as 20261217; 0 for all>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let root, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let pageOf (line: string) =
    try
        use doc = JsonDocument.Parse line
        let whole = doc.RootElement

        let page =
            match whole.TryGetProperty "Page" with
            | true, page -> page
            | _ -> whole

        let text (name: string) =
            match whole.TryGetProperty name with
            | true, value -> value.ToString()
            | _ -> ""

        match Json.deserialize<Page>(page.GetRawText()) with
        | Ok page -> Some((text "Scenario", text "Seed"), page)
        | Error _ -> None
    with _ ->
        None

type Missed =
    { File: string
      Number: int
      Input: string
      Said: bool
      Spell: string
      Asked: bool
      Payable: bool
      Fight: bool
      Hero: string
      Kinds: string list
      Raw: string list }

let kindOf (action: PlannedAction) =
    match action.Kind with
    | Check(_, check, difficulty, _, _) -> $"check %A{check} %A{difficulty}"
    | Impossible reason -> $"refused: {reason}"
    | Attack(target, weapon) -> $"attack {Id.character target} %A{weapon |> Option.map Id.item}"
    | kind -> (string kind).Split([| ' '; '\n' |])[0]

let missedIn file (pages: Page list) =
    let step (world: World, found) (page: Page) =
        let next = Evolve.fold world page.Events

        let missed =
            if page.Input = "" || world.Party.IsEmpty then
                []
            else
                let named = Spellcasting.namedSpells (Cues.outsideQuotes page.Input)

                let raw = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions

                if named.IsEmpty then
                    []
                else
                    let asked = CastChoice.missedCasts world page.Input raw

                    [ for id in world.Party do
                          match world.Characters.TryFind id with
                          | Some({ Spells = Some known } as hero) ->
                              for spell in Set.intersect named known |> Seq.choose Spells.tryFind do
                                  let own = page.Actions |> List.filter (fun action -> action.Actor = id)

                                  let isCast =
                                      own
                                      |> List.exists (fun action ->
                                          match action.Kind with
                                          | Cast(cast, _) -> Id.spell cast = spell.Key
                                          | _ -> false)

                                  let isPayable =
                                      spell.Level = 0
                                      || [ spell.Level .. 9 ]
                                         |> List.exists (fun level ->
                                             hero.Resources.TryFind(Spellcasting.slotPool level)
                                             |> Option.exists (fun uses -> uses.Current > 0))

                                  if not own.IsEmpty && not isCast then
                                      { File = file
                                        Number = page.Number
                                        Input = page.Input
                                        Said = CastChoice.saysCast world page.Input spell id
                                        Spell = spell.Key
                                        Asked = asked |> List.contains (id, spell)
                                        Payable = isPayable
                                        Fight = world.Combat.IsSome
                                        Hero = hero.Name
                                        Kinds = own |> List.map kindOf
                                        Raw = raw |> List.filter (fun action -> action.Actor = id) |> List.map kindOf }
                          | _ -> () ]

        next, missed @ found

    pages |> List.fold step (Evolve.empty, []) |> snd |> List.rev, pages.Length

let files =
    Directory.GetFiles(root, "pages.jsonl", SearchOption.AllDirectories)
    |> Array.filter (fun file ->
        let run = Path.GetRelativePath(root, file)
        since = "0" || String.CompareOrdinal(run.Substring(0, 8), since) >= 0)

let results =
    files
    |> Array.Parallel.collect (fun file ->
        try
            File.ReadLines file
            |> Seq.choose pageOf
            |> Seq.toList
            |> List.groupBy fst
            |> List.map (fun (_, pages) -> missedIn (Path.GetRelativePath(root, file)) (List.map snd pages))
            |> Array.ofList
        with error ->
            eprintfn "%s: %s" file error.Message
            [||])

let missed = results |> Seq.collect fst |> List.ofSeq

printfn
    "files %d, pages %d, spells named by a hero who knows them and not cast %d"
    files.Length
    (results |> Array.sumBy snd)
    missed.Length

for (said, asked, payable, fight), group in
    missed |> List.groupBy (fun one -> one.Said, one.Asked, one.Payable, one.Fight) |> List.sort do
    printfn
        "said %b asked-now %b payable %b fight %b: %d pages, %d lines"
        said
        asked
        payable
        fight
        group.Length
        (group |> List.distinctBy _.Input |> List.length)

for one, group in
    missed
    |> List.groupBy (fun one -> one.Said, one.Asked, one.Payable, one.Input, one.Spell)
    |> List.map (fun (_, group) -> group.Head, group)
    |> List.sortBy (fun (one, _) -> not one.Said, one.Asked, not one.Payable) do
    printfn
        "\n[said %b asked %b pay %b fight %b] x%d %s %s  (%s p%d)\n  %s"
        one.Said
        one.Asked
        one.Payable
        one.Fight
        group.Length
        one.Hero
        one.Spell
        one.File
        one.Number
        one.Input

    for (raw, kinds), many in
        group
        |> List.countBy (fun one -> one.Raw, one.Kinds)
        |> List.sortByDescending snd
        |> List.truncate 4 do
        printfn "    %d: %s  ==>  %s" many (String.concat " + " raw) (String.concat " + " kinds)
