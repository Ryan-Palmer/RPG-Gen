/// A small story used across the tests: Mira (halfling rogue) and Bram (human fighter) at the cliff foot,
/// with a cave above, Old Tam the ferryman, and a wolf.
module RPGGen.Core.Tests.Fixture

open Expecto
open RPGGen.Core

let bible: WorldBible =
    { Title = "The Silver Compass"
      Genre = "low fantasy"
      Tone = "warm, perilous"
      Magic = "rare and feared"
      Limits = "no gods walk the earth"
      ArtStyle = "engraving" }

let mira: Setup.PcSpec =
    { Name = "Mira"
      Pronouns = Some Pronouns.She
      Concept = "halfling rogue"
      Visual = "small halfling woman, copper-red hair, green hooded cloak"
      Description = "quick and wary"
      Class = "rogue"
      Abilities =
        { Str = 8
          Dex = 16
          Con = 12
          Int = 13
          Wis = 12
          Cha = 14 }
      Skills = [ Acrobatics; Athletics; Stealth; Perception ]
      Expertise = [ Stealth; Perception ]
      Gear =
        [ { Name = "Shortsword"
            Kind = Weapon "shortsword"
            Count = 1
            Equip = true }
          { Name = "Leather Armor"
            Kind = Armor "leather-armor"
            Count = 1
            Equip = true }
          { Name = "Rope"
            Kind = Gear
            Count = 1
            Equip = false } ]
      GoldGp = 8 }

let bram: Setup.PcSpec =
    { Name = "Bram"
      Pronouns = Some Pronouns.He
      Concept = "human fighter"
      Visual = "tall grey-bearded man, steel breastplate, round shield"
      Description = "steady"
      Class = "fighter"
      Abilities =
        { Str = 16
          Dex = 12
          Con = 14
          Int = 10
          Wis = 11
          Cha = 10 }
      Skills = [ Athletics; Perception ]
      Expertise = []
      Gear =
        [ { Name = "Longsword"
            Kind = Weapon "longsword"
            Count = 1
            Equip = true }
          { Name = "Chain Mail"
            Kind = Armor "chain-mail"
            Count = 1
            Equip = true }
          { Name = "Shield"
            Kind = Armor "shield"
            Count = 1
            Equip = true } ]
      GoldGp = 4 }

let opening: Setup.OpeningSpec =
    { Bible = bible
      StartName = "Cliff Foot"
      StartDescription = "a shingle beach under a slick cliff"
      StartVisual = "grey cliff, shingle, cold sea"
      Party = [ mira; bram ]
      Weather = "cold rain"
      StartMinutes = 17 * 60 + 40
      Brief = None
      Given = []
      Nearby = [] }

let openingEvents = Expect.wantOk (Setup.opening opening) "the fixture opening is valid"

/// `count` values from a generator, the same ones on every run (Gen.sample draws new ones each time). For a test that
/// counts what a generator makes: it must not fail on an unlucky draw. A property keeps drawing new cases, since a case
/// that breaks it is a real fault.
let sampled count generator = FsCheck.FSharp.Gen.sampleWithSeed (FsCheck.Rnd 1UL) 50 count generator

let ctx rolls : Decide.Context =
    { Rng = Rng.fixedRolls rolls
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      Healing = None
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let apply (before: World) ops =
    let after, events, rejected = Decide.applyOps (ctx [ 4 ]) before ops

    match rejected with
    | [] -> after, events
    | rejected -> failwithf "rejected: %A" rejected

let npcAs pronouns name statBlock : Op =
    CreateCharacter
        { Name = name
          Pronouns = pronouns
          Concept = name
          Visual = name
          Description = name
          StatBlock = statBlock
          Attitude = Indifferent
          Place = Place "here"
          Carrying = [] }

/// One whose pronouns nobody recorded, as in a log before #311.
let npc name statBlock = npcAs None name statBlock

/// Opening + a cave connected above + Old Tam + a wolf.
let world, setupEvents =
    let opened = Evolve.fold Evolve.empty openingEvents

    let built, events =
        apply
            opened
            [ CreateLocation
                  { Name = "Ledge Cave"
                    Description = "a dry cave"
                    Visual = "dark cave mouth"
                    ConnectTo = Some(Place "here")
                    WayThere = "up the slick rock"
                    WayBack = "down to the beach"
                    PartyEntersNow = false }
              npcAs (Some Pronouns.He) "Old Tam" None
              npcAs (Some Pronouns.It) "Wolf" (Some "wolf") ]

    built, openingEvents @ events

let mira' (current: World) = current.Characters[CharacterId "mira"]
let bram' (current: World) = current.Characters[CharacterId "bram"]
let wolf (current: World) = current.Characters[CharacterId "wolf"]
