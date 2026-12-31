// People dead on the page by its own plain words (`Deaths.isPlain`) and alive in the log, and bodies made as living people
// (docs/design/nobody-here.md). No model.
//   dotnet fsi spikes/nobody-here/dead.fsx <out.txt> [<stories folder>]
#load "read.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let bodyWords = set [ "corpse"; "body"; "carcass"; "remains"; "dead"; "slain"; "lifeless"; "cadaver" ]
let lines = ResizeArray<string>()
let mutable turns = 0
let mutable off = 0

for turn in Read.turns (fsi.CommandLineArgs |> Array.tryItem 2) do
    turns <- turns + 1
    let page = turn.Page
    let place = $"{turn.Run} {turn.Story} p{page.Number}"
    let sentences (text: string) = text.Split([| '.'; '!'; '?' |])

    let isAlive (person: Character) =
        person.Life <> Dead && person.Kind = NonPlayer && not (List.contains person.Id turn.After.Party)

    if page.Round.IsNone && turn.Before.Combat.IsNone then
        off <- off + 1

        for person in turn.After.Characters.Values do
            if isAlive person && person.Location = turn.After.PartyLocation then
                let inPage, inBeat = Deaths.isPlain page.Narration person, Deaths.isPlain page.Beat person

                if inPage || inBeat then
                    let near =
                        (if inPage then page.Narration else page.Beat)
                        |> sentences
                        |> Array.filter (fun text ->
                            Cues.namesSomeone person.Name (Id.character person.Id) text
                            || Cues.wholeWords([ "dead|died|corpse|lifeless|breath|breathing|life|spirit" ]).IsMatch text)
                        |> String.concat ". "

                    lines.Add $"""TOLD {(if inPage && inBeat then "both" elif inPage then "page" else "beat")} | {person.Name} | {person.StatBlock} | {near.Trim().Replace('\n', ' ')} | {place}"""

    // The player's own line speaks of a dead body, the log has none here, and somebody of no party is here alive.
    let treated =
        Cues.wholeWords [ @"dead (?:man|woman|body|messenger|courier|guard|stranger)(?:['’]s)?|corpses?|(?:the|his|her|their) body|bodies" ]

    if page.Round.IsNone && turn.Before.Combat.IsNone && treated.IsMatch(Cues.outsideQuotes page.Input) then
        let here =
            World.present turn.Before
            |> List.filter (fun person -> not (List.contains person.Id turn.Before.Party) && not (person.Tags.Contains "hidden"))

        let isBody (person: Character) = person.Life = Dead || Names.isBody person.Name

        if not here.IsEmpty && not (here |> List.exists isBody) then
            let last = turn.Earlier |> List.last |> _.Narration
            lines.Add $"""TREATED {here |> List.map _.Name |> String.concat ", "} | {page.Input.Replace('\n', ' ')} | BEFORE {last.Replace('\n', ' ')} | {place}"""

    for event in page.Events do
        match event with
        | CharacterCreated person when isAlive person ->
            let has (text: string) = not (Set.intersect bodyWords (Cues.words text)).IsEmpty

            if has person.Name || has person.Concept then
                let after = turn.After.Characters.TryFind person.Id |> Option.map _.Life
                let where = if has person.Name then "name" else "concept"
                lines.Add $"BODY {where} | {person.Name} | {person.Concept} | {person.Visual} | {person.StatBlock} {person.Attitude} {after} | {place}"
        | _ -> ()

printfn $"{turns} turns, {off} outside a fight"
lines |> Seq.countBy (fun line -> let kind = line.Split('|')[0] in if kind.StartsWith "TREATED" then "TREATED " else kind) |> Seq.sort |> Seq.iter (fun (kind, count) -> printfn $"{kind}{count}")
File.WriteAllLines(fsi.CommandLineArgs[1], lines)
