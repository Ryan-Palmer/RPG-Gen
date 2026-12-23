/// The fake engine's companion (#224), for the Party tab and Playwright: a turn whose words say that Wren joins brings
/// her into the party, and one that says that Wren parts sends her off; one that says she arrives only brings her. The
/// `/recruit` command is the real one with fixed dice: a 1 for Intimidation, which nobody here gives in to, else a 20. Every state change comes from Core
/// (`Decide.newNpc`, `Companions.join`, `Companions.leave`), so the pages fold like real ones.
module RPGGen.Server.FakeCompanion

open System
open RPGGen.Core

let private wren = CharacterId "wren"

let private says (word: string) (input: string) =
    input.Contains("wren", StringComparison.OrdinalIgnoreCase)
    && input.Contains(word, StringComparison.OrdinalIgnoreCase)

let private arrives (world: World) =
    if world.Characters.ContainsKey wren then
        []
    else
        Decide.newNpc
            world
            { Name = "Wren"
              Pronouns = Some Pronouns.She
              Concept = "a wrecker who lights false beacons"
              Visual = "a lean woman with cropped grey hair and a patched oilskin coat"
              Description = "salt-stained and watchful"
              StatBlock = None
              Attitude = Friendly
              Place = Place "here"
              Carrying = [ "Storm Lantern" ] }
            world.PartyLocation
            wren

/// Words that ask Wren to join are asked about first, as in the real pipeline.
let offers (players: World) (input: string) =
    if says "will you join us" input && players.Characters.ContainsKey wren then Some wren else None

/// The events the player's words ask for: none for any other turn, or when Core refuses them.
let events (world: World) (input: string) : Event list =
    let change (before: World) (rule: World -> Character -> Lookup.Checked<Event list>) =
        before.Characters.TryFind wren
        |> Option.map (rule before >> Result.defaultValue [])
        |> Option.defaultValue []

    if says "arrives" input then
        arrives world
    elif says "joins" input then
        let arriving = arrives world
        let here = Evolve.fold world arriving
        arriving @ change here (fun world person -> Companions.join world "ranger" person)
    elif says "parts" input then
        change world (fun world person -> Companions.leave world Indifferent person)
    else
        []

/// The `/recruit` turn's page: its roll, and what comes of it.
let recruited (world: World) (ask: Recruit.Ask) (page: Page) =
    let action = Recruit.action world ask (Some Recruit.Persuadable)
    let dice = List.replicate 2 (if ask.Skill = Intimidation then 1 else 20)
    let mechanics = Mechanics.run (Rng.fixedRolls dice) world [ action ]
    let person = world.Characters[ask.Who]

    let settled =
        match Recruit.reply action mechanics.Rolls with
        | Recruit.Joins -> Companions.join world "ranger" person |> Result.defaultValue []
        | _ -> [ Recruit.refused world person ]

    { page with
        Actions = [ action ]
        Rolls = mechanics.Rolls
        Events = page.Events @ settled }
