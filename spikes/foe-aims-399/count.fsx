/// The counts in docs/design/foe-aims.md, over every saved story run. No model, and no story text is printed.
/// dotnet fsi spikes/foe-aims-399/count.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

type Row =
    { Key: string
      Fight: string
      Round: int
      Talker: bool
      Beast: bool
      TalkerUp: bool
      Words: int
      Heroes: int
      NewlyDown: bool
      BeastHalved: bool
      Left: bool }

let blockOf (character: Character) = character.StatBlock |> Option.bind Srd.tryStatBlock
let talks character = blockOf character |> Option.exists _.Talks

let isBeast (character: Character) =
    character.StatBlock |> Option.exists (fun _ -> Srd.temperament character.StatBlock = Srd.Pack)

let words (text: string) = (Pacing.words text).Length

let rowsOf (pages: Page list) =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    List.zip3 (List.truncate pages.Length worlds) (List.tail worlds) pages
    |> List.filter (fun (_, _, page) -> page.Round.IsSome && page.Number > 0)
    |> List.mapFold
        (fun fight (before, after, page) ->
            let key = page.Input + string (page.Narration.GetHashCode())
            let fight = if page.Round = Some 1 || fight = "" then key else fight

            let foes =
                after.Combat
                |> Option.orElse before.Combat
                |> Option.map (fun combat ->
                    combat.Order
                    |> List.filter (fun combatant -> combatant.Side = FoeSide)
                    |> List.choose (fun combatant -> after.Characters.TryFind combatant.Id))
                |> Option.defaultValue []

            let heroes life (world: World) =
                world.Party
                |> List.choose world.Characters.TryFind
                |> List.filter (fun hero -> hero.Life = life)
                |> List.length

            let halved (foe: Character) =
                before.Characters.TryFind foe.Id
                |> Option.exists (fun was -> Tactics.crossed (1, 2) foe.Hp.Max was.Hp.Current foe.Hp.Current)

            let up (foe: Character) = foe.Life = Alive && foe.Attitude = Hostile && foe.Location = after.PartyLocation

            { Key = key
              Fight = fight
              Round = page.Round |> Option.defaultValue 0
              Talker = foes |> List.exists talks
              Beast = foes |> List.exists isBeast
              TalkerUp = foes |> List.exists (fun foe -> talks foe && up foe)
              Words = words page.Narration
              Heroes = before.Party.Length
              NewlyDown = heroes Alive after > 0 && heroes Down after > heroes Down before
              BeastHalved = foes |> List.exists (fun foe -> isBeast foe && up foe && halved foe)
              Left = Evolve.pageEvents page |> List.contains (FightEnded FightEnd.Fled) },
            fight)
        ""
    |> fst

let rows =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.map (fun folder -> Path.Combine(folder, "pages.jsonl"))
    |> List.filter File.Exists
    |> List.collect (fun file ->
        match
            (try
                Images.readSet file
             with _ ->
                 Error "unreadable")
        with
        | Ok stories -> stories |> List.collect (fun (_, _, pages) -> rowsOf pages)
        | Error _ -> [])
    |> List.distinctBy _.Key

let fights = rows |> List.groupBy _.Fight |> List.map snd
let having test = fights |> List.filter (List.exists test) |> List.length

printfn
    "%d round pages, %d fights; with a talker %d, with a beast %d"
    rows.Length
    fights.Length
    (having _.Talker)
    (having _.Beast)

printfn
    "fights where: the party left %d (a talker there %d); a hero falls while a talking foe stands %d; a beast is halved and still stands %d"
    (having _.Left)
    (having (fun row -> row.Left && row.Talker))
    (having (fun row -> row.NewlyDown && row.TalkerUp))
    (having _.BeastHalved)

let first =
    rows |> List.filter (fun row -> row.Round = 1 && row.Talker) |> List.map _.Words |> List.sort

printfn
    "first rounds with a talker %d: median %d words, 141 to 160 %d, over 160 %d"
    first.Length
    first[first.Length / 2]
    (first |> List.filter (fun count -> count > 140 && count <= 160) |> List.length)
    (first |> List.filter (fun count -> count > 160) |> List.length)
