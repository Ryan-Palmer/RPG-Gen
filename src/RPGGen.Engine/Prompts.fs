/// What the models see. Every prompt starts with the same stable prefix (world bible and state slice), so
/// LM Studio can reuse its prompt cache across the Interpreter, Resolver and Narrator calls of a page.
module RPGGen.Engine.Prompts

open System
open System.Text
open RPGGen.Core

let private clock (GameTime minutes) =
    let day = minutes / 1440 + 1
    let hour = (minutes % 1440) / 60
    let minute = minutes % 60
    $"day {day}, {hour:D2}:{minute:D2}"

let private gold cp =
    let gp, sp, copper = cp / 100, (cp % 100) / 10, cp % 10

    [ if gp > 0 then
          $"{gp} gp"
      if sp > 0 then
          $"{sp} sp"
      if copper > 0 then
          $"{copper} cp" ]
    |> function
        | [] -> "no coin"
        | parts -> String.Join(" ", parts)

let private conditions (character: Character) =
    [ match character.Life with
      | Down -> "DOWN at 0 HP"
      | Dead -> "DEAD"
      | Alive -> ()
      for KeyValue(condition, _) in character.Conditions do
          string condition
      if character.Exhaustion > 0 then
          $"Exhaustion {character.Exhaustion}" ]
    |> function
        | [] -> "none"
        | parts -> String.Join(", ", parts)

let private live (item: Item) = not (item.Tags.Contains "destroyed")

let private itemLine (world: World) (owner: Character option) (item: Item) =
    let equipped = owner |> Option.exists (fun character -> character.Equipped.Contains item.Id)
    let quantity = if item.Quantity > 1 then $" x{item.Quantity}" else ""

    let kind =
        match item.Kind with
        | Weapon key -> $" (weapon: {key})"
        | Armor key -> $" (armour: {key})"
        | Treasure value -> $" (worth {gold value})"
        | Gear -> ""

    let inside =
        world.Items.Values
        |> Seq.filter (fun content -> live content && content.Holder = InContainer item.Id)
        |> Seq.map (fun content -> $"{content.Name} [{Id.item content.Id}]")
        |> Seq.toList

    let contents = if inside.IsEmpty then "" else $"""; contains {String.Join(", ", inside)}"""
    let tags = if item.Tags.IsEmpty then "" else $""" <{String.Join(", ", item.Tags)}>"""
    $"""{item.Name} [{Id.item item.Id}]{quantity}{kind}{(if equipped then " equipped" else "")}{tags}{contents}"""

let private tags (tagSet: Set<string>) = if tagSet.IsEmpty then "" else $""" <{String.Join(", ", tagSet)}>"""

let private sheet (world: World) (character: Character) =
    let classLevel =
        character.Class
        |> Option.bind Srd.tryClass
        |> Option.map (fun classInfo -> $"{classInfo.Name} {character.Level}")
        |> Option.defaultValue "NPC"

    let abilities = character.Abilities

    let held =
        World.itemsHeldBy character.Id world
        |> List.filter live
        |> List.map (itemLine world (Some character))

    let skills =
        character.SkillProficiencies
        |> Seq.map (fun skill -> $"{skill} +{Sheet.skillBonus character skill}")
        |> fun parts -> String.Join(", ", parts)

    $"""- {character.Name} [{Id.character character.Id}]: {character.Concept}; {classLevel}; HP {character.Hp.Current}/{character.Hp.Max}; AC {character.ArmorClass}; conditions: {conditions character}{tags character.Tags}
  Str {abilities.Str} Dex {abilities.Dex} Con {abilities.Con} Int {abilities.Int} Wis {abilities.Wis} Cha {abilities.Cha}; skilled: {skills}; {gold character.Gold}
  Looks: {character.Visual}. Now: {character.Description}
  Carrying: {(if held.IsEmpty then "nothing" else String.Join("; ", held))}"""

let private npcLine (world: World) (character: Character) =
    let held = World.itemsHeldBy character.Id world |> List.filter live |> List.map _.Name
    let carrying = if held.IsEmpty then "" else $"""; carrying {String.Join(", ", held)}"""

    $"- {character.Name} [{Id.character character.Id}]: {character.Concept}; {character.Attitude}; HP {character.Hp.Current}/{character.Hp.Max}; AC {character.ArmorClass}; conditions: {conditions character}{tags character.Tags}{carrying}. {character.Description}"

/// The latest page with a chronicle entry (#29), and the entry.
let latestChronicle (pages: Page list) : (Page * Chronicle) option =
    pages
    |> List.choose (fun page -> page.Chronicle |> Option.map (fun chronicle -> page, chronicle))
    |> List.tryLast

/// The slice's account of the story so far, from the pages before the one being written: its lines, or none before
/// the first page. With no chronicle entry: a blank line, the heading and one line per page with the page's number.
/// With one (#29): the latest entry's whole story, then one line per page since. The continuity quiz (Eval/Quiz.fs)
/// asks from these same lines, so it measures what a turn would see.
let storySoFar (pages: Page list) : string list =
    let lines (pages: Page list) = [ for page in pages -> $"{page.Number}. {page.Summary}" ]

    match pages, latestChronicle pages with
    | [], _ -> []
    | _, None -> [ ""; "STORY SO FAR (one line per page):"; yield! lines pages ]
    | _, Some(chronicled, chronicle) ->
        let since = pages |> List.filter (fun page -> page.Number > chronicled.Number)

        [ ""
          $"STORY SO FAR (pages 0 to {chronicled.Number}, in short):"
          chronicle.WholeStory
          if not since.IsEmpty then
              ""
              "SINCE THEN (one line per page):"
              yield! lines since ]

/// The state slice: everything the models may rely on, with ids in [brackets], ending with the story so far
/// (storySoFar) over `pages`, the pages before the one being written.
let stateSlice (world: World) (pages: Page list) =
    let bible = world.Bible
    let here = world.Locations[world.PartyLocation]
    let others = World.present world |> List.filter (fun character -> character.Kind = NonPlayer)
    let loose = World.itemsAt here.Id world |> List.filter live

    let elsewhere =
        world.Locations.Values |> Seq.filter (fun location -> location.Id <> here.Id) |> Seq.toList

    let peopleAt (location: Location) =
        world.Characters.Values
        |> Seq.filter (fun character -> character.Location = location.Id && character.Kind = NonPlayer)
        |> Seq.map (fun character -> $"{character.Name} [{Id.character character.Id}]")
        |> Seq.toList

    let questLine (quest: Quest) =
        let status =
            match quest.Status with
            | Active -> "active"
            | Completed outcome -> $"completed ({outcome})"
            | Failed outcome -> $"failed ({outcome})"

        let notes = if quest.Notes.IsEmpty then "" else $""" Notes: {String.Join(" ", quest.Notes)}"""
        $"- {quest.Title} [{Id.quest quest.Id}], {status}: {quest.Goal}.{notes}"

    let section title (lines: string list) = if lines.IsEmpty then [] else "" :: title :: lines

    // A written world may leave tone, magic or limits empty: those parts are left out, not sent as bare labels.
    let worldLine =
        [ "Tone", bible.Tone; "Magic", bible.Magic; "Never", bible.Limits ]
        |> List.filter (fun (_, value) -> not (String.IsNullOrWhiteSpace value))
        |> List.map (fun (label, value) -> $" {label}: {value}.")
        |> String.concat ""

    [ yield $"WORLD: {bible.Title}. Genre: {bible.Genre}.{worldLine}"
      yield $"TIME: {clock world.Clock}. WEATHER: {world.Weather}."
      yield ""
      yield "PARTY:"
      for id in world.Party -> sheet world world.Characters[id]
      yield ""
      yield $"HERE: {here.Name} [{Id.location here.Id}]{tags here.Tags}. {here.Description}"
      for way in here.Exits ->
          let destination = world.Locations.TryFind way.To |> Option.map _.Name |> Option.defaultValue "?"
          $"  Exit: {way.Label} -> {destination} [{Id.location way.To}]{tags way.Tags}"
      if not others.IsEmpty then
          yield "  People and creatures here:"
          for character in others -> "  " + npcLine world character
      if not loose.IsEmpty then
          yield "  Things here:"
          for item in loose -> $"  - {itemLine world None item}"
      yield!
          section
              "OTHER KNOWN PLACES:"
              [ for location in elsewhere ->
                    let people = peopleAt location
                    let who = if people.IsEmpty then "" else $"""; people: {String.Join(", ", people)}"""
                    $"- {location.Name} [{Id.location location.Id}]{tags location.Tags}: {location.Description}{who}" ]
      yield! section "QUESTS:" [ for quest in world.Quests.Values -> questLine quest ]
      yield! section "FACTS:" [ for KeyValue(key, value) in world.Facts -> $"- {key} = {value}" ]
      yield! section "LORE:" [ for lore in world.Lore -> $"- {lore}" ]
      yield! storySoFar pages ]
    // AppendLine's ending after every line, the last included: the prompts (and cassette keys) stay byte-identical.
    |> List.map (fun line -> line + Environment.NewLine)
    |> String.concat ""

let private name (world: World) id =
    world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let private d20 (roll: D20) =
    let faces =
        match roll.Faces with
        | [ one ] -> string one
        | many -> $"""{String.Join(" and ", many)} ({roll.Advantage}, kept {roll.Kept})"""

    let modifier = if roll.Modifier >= 0 then $"+ {roll.Modifier}" else $"- {-roll.Modifier}"
    $"rolled {faces} {modifier} = {roll.Total}"

/// A combatant's distance from the party, in words.
let private zoneWords =
    function
    | Close -> "close"
    | Near -> "a move away"
    | Far -> "far off"

/// The dice results, plainly, for the Resolver.
let rolls (world: World) (results: RollResult list) =
    [ for result in results do
          match result with
          | Checked(who, kind, dc, roll, ok) ->
              let what =
                  match kind with
                  | SkillCheck skill -> $"{skill} check"
                  | AbilityCheck ability -> $"{ability} check"
                  | SavingThrow ability -> $"{ability} saving throw"

              $"""- {name world who}: {what} against DC {dc}: {d20 roll}: {(if ok then "SUCCESS" else "FAILURE")}"""
          | Contested(who, roll, opponent, opposing, wins) ->
              $"- {name world who} {d20 roll} against {name world opponent} {d20 opposing}: {(if wins then name world who else name world opponent)} WINS"
          | Attacked(who, target, weapon, roll, ac, hit, critical, damage) ->
              let outcome =
                  if critical then $"CRITICAL HIT for {damage} damage"
                  elif hit then $"HIT for {damage} damage"
                  else "MISS"

              $"- {name world who} attacks {name world target} with {weapon}: {d20 roll} against AC {ac}: {outcome}"
          | Unrolled who -> $"- {name world who}: no roll needed"
          | Refused(who, why) -> $"- {name world who}: cannot do this ({why})"
          // Round pages (#95); nothing rolls these yet. Ticket 7 groups the lines by turn.
          | Initiative(who, roll, total) ->
              $"""- {String.Join(", ", who |> List.map (name world))}: initiative {d20 roll}: {total}"""
          | DeathSave(who, roll, tally) ->
              $"- {name world who}: death saving throw {d20 roll}: {tally.Successes} successes, {tally.Failures} failures"
          | Skipped(who, why) -> $"- {name world who}: loses the turn ({why})"
          | Closed(who, toward, zone) ->
              $"- {name world who} spends the turn closing on {name world toward} (now {zoneWords zone})" ]
    |> fun lines -> String.Join("\n", lines)

/// Events rendered as plain facts (for the Resolver after mechanics, and for the Narrator).
let facts (before: World) (after: World) (events: Event list) =
    let characterName id = name after id
    let locationName id = after.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)
    let itemName id = after.Items.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.item id)

    let holder =
        function
        | InLocation location -> $"left at {locationName location}"
        | HeldBy character -> $"now with {characterName character}"
        | InContainer container -> $"put inside {itemName container}"

    // A pool's use spent on this page (#197): its count went down from the page's start. A rest's refill raises it.
    let spent who pool current =
        before.Characters.TryFind who
        |> Option.bind _.Resources.TryFind(pool)
        |> Option.exists (fun resource -> resource.Current > current)

    // Each event beside the one after it: a Second Wind's own spend is followed by its heal (`Decide.useFeature`).
    let withNext =
        match events with
        | [] -> []
        | _ :: rest -> List.zip events ((rest |> List.map Some) @ [ None ])

    [ for change, next in withNext do
          match change with
          | CharacterCreated character -> $"{character.Name} appears: {character.Description}"
          | ItemCreated item -> $"there is {item.Name}: {item.Description}"
          | LocationCreated location -> $"a place: {location.Name}, {location.Description}"
          | ExitAdded(from, way) -> $"from {locationName from}, {way.Label} leads to {locationName way.To}"
          | CharacterMoved(who, toward) -> $"{characterName who} goes to {locationName toward}"
          | PartyMoved(toward, _) -> $"the party goes to {locationName toward}"
          | ItemTransferred(item, toward) -> $"{itemName item}: {holder toward}"
          | ItemDestroyed(item, why) -> $"{itemName item} is destroyed ({why})"
          | Damaged(who, amount, damageType, why, hp) ->
              let state =
                  if hp.Current = 0 then "and falls"
                  elif hp.Current * 2 < hp.Max then "and is badly hurt"
                  else "and is hurt"

              $"{characterName who} takes {damageType} damage from {why} {state}"
          | Healed(who, 0, _) -> $"{characterName who} is already unhurt, and nothing heals"
          | Healed(who, _, _) -> $"{characterName who} recovers some strength"
          | LifeChanged(who, Down) -> $"{characterName who} is down, unconscious"
          | LifeChanged(who, Dead) -> $"{characterName who} dies"
          | LifeChanged(who, Alive) -> $"{characterName who} is conscious again"
          | ConditionAdded(who, condition, _) -> $"{characterName who} is now {condition}"
          | ConditionRemoved(who, condition) -> $"{characterName who} is no longer {condition}"
          | ExhaustionSet(who, level) -> $"{characterName who} is exhausted (level {level})"
          | AttitudeChanged(who, attitude) -> $"{characterName who} is now {attitude} toward the party"
          | FactSet(key, value) -> $"{key}: {value}"
          | LoreAdded text -> text
          | QuestStarted quest -> $"a new purpose: {quest.Title} ({quest.Goal})"
          | QuestNoted(quest, note) -> note
          | QuestEnded(quest, Completed outcome) -> $"{after.Quests[quest].Title} is done: {outcome}"
          | QuestEnded(quest, Failed outcome) -> $"{after.Quests[quest].Title} has failed: {outcome}"
          | TimeAdvanced minutes when minutes >= 60 -> $"{minutes / 60} hours pass"
          | WeatherSet weather -> $"the weather turns: {weather}"
          | LevelGained(who, level, _) -> $"{characterName who} grows stronger (level {level})"
          | Equipped(who, item) -> $"{characterName who} readies {itemName item}"
          | GoldChanged(who, cp) when cp > 0 -> $"{characterName who} gains {gold cp}"
          | GoldChanged(who, cp) -> $"{characterName who} pays {gold -cp}"
          | DescriptionUpdated(_, text) -> text
          // Combat (#95); nothing emits these yet. Timers show as ConditionAdded/Removed.
          | FightBegan combat ->
              $"""a fight begins: {String.Join(", ", combat.Order |> List.map (fun combatant -> characterName combatant.Id))}"""
          | RoundBegan round -> $"round {round} of the fight"
          | CombatantJoined combatant -> $"{characterName combatant.Id} joins the fight"
          | CombatantLeft(who, LeftHow.Fled) -> $"{characterName who} flees the fight"
          | CombatantLeft(who, LeftHow.Yielded) -> $"{characterName who} yields"
          | ZoneChanged(who, zone) -> $"{characterName who} is now {zoneWords zone}"
          | DeathSaveRolled(who, tally) when tally.Successes >= 3 -> $"{characterName who} is stable"
          | DeathSaveRolled(who, tally) ->
              $"{characterName who} clings to life ({tally.Successes} successes, {tally.Failures} failures)"
          | FightEnded FightEnd.Won -> "the fight is won"
          | FightEnded FightEnd.Fled -> "the party escapes the fight"
          | FightEnded FightEnd.Surrendered -> "the party surrenders"
          | FightEnded FightEnd.PartyFell -> "the whole party has fallen"
          | FightEnded FightEnd.Routed -> "the foes break off and are gone; the fight is over, but they live"
          // Class features in effect (#27). A Dodge's end is not news.
          | FeatureStarted(who, held) ->
              match held.Feature with
              | Raging -> $"{characterName who} is in a battle rage"
              | Inspired(_, from) -> $"{characterName who} is inspired by {characterName from}"
              | Dodging -> $"{characterName who} is on guard, hard to hit"
              | InnateSorcery -> $"{characterName who}'s magic flares"
          | FeatureEnded(who, Raging, why) -> $"{characterName who}'s rage ends ({why})"
          | FeatureEnded(who, Inspired _, "spent on a failed roll") ->
              $"{characterName who} draws on the inspiration and it is spent"
          | FeatureEnded(who, Inspired _, _) -> $"{characterName who}'s inspiration fades"
          // Tactical Mind (#197): a Second Wind use spent with no heal after it turned a failed check or contest.
          | ResourceSet(who, pool, current) when
              pool = Features.Pools.secondWind
              && spent who pool current
              && not (
                  match next with
                  | Some(Healed(healed, _, _)) -> healed = who
                  | _ -> false
              )
              ->
              $"{characterName who}'s quick thinking turns the attempt"
          // Uncanny Metabolism (#197): its use refills Focus; its heal, if any, is a Healed line of its own.
          | ResourceSet(who, pool, current) when pool = Features.Pools.uncannyMetabolism && spent who pool current ->
              $"{characterName who}'s breath steadies and focus returns"
          | _ -> () ]
    |> List.distinct

// ---------- instructions ----------

let interpreter =
    """You turn what the player writes into actions for a D&D 5e storybook game. The code rolls the dice;
you only classify. Write one action per party member who does something (usually just one). Field order is
your reasoning order: actor, a one-line present-tense intent, then the kind.

Ask of each action: is the character trying something that could fail in an interesting way? If so it is a
Check (or a Contest or an Attack), never NoRoll. Rolls make the story; when in doubt, roll.
What each check covers (SRD):
  Athletics: climbing, swimming, jumping, grappling, shoving. Acrobatics: balance, tumbling, slipping free.
  SleightOfHand: fine handiwork such as lockwork, disarming small traps, palming, picking pockets.
  Stealth: moving or hiding unseen. Perception: noticing with the senses. Investigation: searching and
  deducing from clues. Insight: reading intentions. Persuasion, Deception, Intimidation: influencing someone
  who resists. Survival: tracking, foraging, finding the way. History, Arcana, Religion, Nature: recalling
  knowledge. AnimalHandling: calming or directing beasts. Medicine: tending the hurt or diagnosing.
  AbilityCheck Strength: raw force such as bursting, lifting or prying. SavingThrow: resisting something
  that happens to the character (Dexterity to dodge, Constitution to endure, Wisdom to keep one's mind).
Helping someone else is not its own roll: give the helped character Advantage instead.

Kinds:
- Check: give the reason first, then the skill (SkillCheck),
  a raw ability (AbilityCheck) or a saving throw against a danger (SavingThrow), then the difficulty:
  VeryEasy 5, Easy 10, Medium 15, Hard 20, VeryHard 25, NearlyImpossible 30. Most tasks are Easy to Hard.
  Advantage only when circumstances clearly help (an ally helping, perfect tools); Disadvantage when they
  clearly hinder (darkness, haste, injury). Otherwise Normal.
- Contest: someone actively opposes (sneaking past a watchful guard: Stealth against their Perception;
  wrestling: Athletics against Athletics or Acrobatics).
- Attack: striking someone. Give the target and the weapon item the actor holds (null for unarmed or a
  creature's natural weapon). Attacks are for real violence only.
- TakeRest: ShortRest (one hour) or LongRest (eight hours).
- NoRoll: only for talking, asking, looking around, easy or safe actions, walking along a known exit.
- Impossible: the world rules or the sheet forbid it (using an item nobody holds, going somewhere unknown
  without exploring, magic the character does not have). Say why.
Use only ids that exist in the state. The party moves together; nobody splits off."""

let resolver =
    """You are the rules-keeper of an illustrated D&D storybook. The code has already rolled the dice and applied
attack damage and rests. Decide what happens because of the action and the results, then list the lasting
state changes as ops. Respect the dice: a failure fails (perhaps with a cost), a success succeeds.

Write the Beat first: two to four plain sentences saying what happens, including how people react. Then the
Time the page takes, as a DM would judge it: Moments (Seconds, under a minute) for a quick act or exchange;
Minutes for searching, a talk, a climb or a short walk; Hours for long work or waiting; Travel for a journey,
with its Miles, Pace (Slow, Normal or Fast) and Terrain (Rough for forest, swamp, snow, rubble or mountains),
and code works out how long it takes. Then the ops that make the beat true. Every change that matters later must be an op; the narrator may not invent any.
Anything new the beat brings into the story that the party could use, open, take, talk to or go to later (a
container, an object, a person, a way onward) must be created now, or it does not exist.

Op rules:
- Ids: refer only to ids in [brackets]. New things get their ids from their names, so you cannot refer to
  a new thing by id on the page it appears. Instead: Place and ConnectTo take "here" (the party's location
  after the earlier ops); a new item's Destination is "here" (on the ground), a person's id (they carry it),
  a place's id, or a container's id (inside it). To give a new thing to someone, create it with their id as
  its Destination.
- CreateCharacter for a new person or creature (StatBlock: an SRD key such as bandit, guard, wolf, commoner,
  noble, scout, cultist, priest-acolyte, goblin-warrior, skeleton, zombie, ogre, brown-bear, giant-rat,
  bandit-captain, or none). Names are display names as people would say them, never slugs.
- CreateLocation when the party reaches a place that is not yet in the state, even one mentioned in a
  description: ConnectTo "here"; WayThere says how one goes from here to the new place, WayBack how one
  returns; PartyEntersNow true if the whole party goes there now.
- MoveParty to travel to a known place. The party never splits: if only some of them get somewhere (one
  climbs ahead), the party has not moved yet; say so in the beat. MoveCharacter is for NPCs only.
- TransferItem when an existing thing changes hands: its Destination is the receiver's id.
- CreateItem: Category Gear, Weapon or Armor (with its SRD key, e.g. longsword, dagger, shortbow,
  leather-armor, chain-mail, shield) or Treasure (with ValueCp).
- Fall when someone really falls (off a cliff, down a shaft, from a window): Feet is how far. Code rolls the
  damage (1d6 per 10 feet, none under 10 feet). A slip, stumble, bump or scrape with no real fall is no op at all.
- Damage is only for other hazards (traps, fire, poison, freezing water), never for attacks or falls, and only
  if the beat says someone is hurt. Nuisance for a minor hazard (a poisoned needle, a burn), Deadly for a real
  catastrophe (a collapsing roof).
- Heal only for healing magic or potions. Never for rests (the code already did that).
- AddCondition with SRD conditions (Prone, Poisoned, Frightened, Restrained, ...) and minutes, or null.
- UpdateDescription only for a lasting change to a person or thing. Never to retell the scene. Places keep
  their descriptions: mark lasting changes to a place with SetTag.
- AwardXp only for a real achievement: Low (a clever solution), Moderate (a hard-won success), High (a quest
  completed or a dangerous foe overcome).
- ChangeGold in copper (1 gp = 100 cp); negative to pay.
- StartQuest when the party takes on a task or swears to a goal that lasts beyond this page (Title: a few
  words; Goal: what counts as done). UpdateQuest, CompleteQuest or FailQuest for a quest already in the state.
  Not for a question answered or an errand finished on this page.
- SetFact, SetTag, AddLore for anything else worth remembering.
An empty ops list is fine when nothing lasting changes.

Illustration.Shot: one line for the illustrator: who does what, where, seen from where. Mood: a few words.
Summary: one sentence, past tense, for the table of contents."""

let narrator =
    """You write the next page of an illustrated storybook that will be read aloud.
Retell what has just happened from the beat and the facts you are given, in warm, vivid prose: past tense,
third person, 90 to 160 words, no headings, no lists, no quotation of dice, numbers or game words (never
'DC', 'HP', 'check', 'roll', 'damage', 'level').
Add sight, sound, smell and feeling. Do not add new named people, places, objects or events beyond the beat
and the facts: anything that matters has already been decided. Dialogue is welcome if the beat implies it.
Do not describe the storyteller or the telling; begin inside the story. Do not repeat the weather or the
characters' looks from earlier pages unless they changed; keep each page fresh.
End on a moment that invites the next deed, without asking a question."""

let interpretUser (slice: string) (input: string) = $"{slice}\nTHE PLAYER WRITES:\n{input}"

/// What a usable class feature does, in a few plain words for the feature note (no numbers: the code has them).
let private featureWords (entry: Features.Usable) =
    match entry.Key with
    | "rage" -> "a battle rage"
    | "second-wind" -> "regains some hit points"
    | "bardic-inspiration" -> "gives another creature a die to add to a failed roll"
    | "lay-on-hands" -> "heals a creature by touch, or ends its poison"
    | "divine-spark" -> "heals a friend or sears a foe"
    | "turn-undead" -> "drives back the undead"
    | "divine-sense" -> "senses celestials, fiends and undead nearby"
    | "flurry-of-blows" -> "two unarmed strikes at a foe"
    | "patient-defense" -> "guards against attacks until the next turn"
    | "step-of-the-wind" -> "breaks away and dashes"
    | _ -> entry.Name

/// The feature note (#27, docs/design/class-features.md), appended after the player's words for the Interpreter and
/// the orders call, only when a feature is offered (`ClassFeatures.offered`): the feature kind is in the schema only
/// then, and the slice does not list who has what. Empty otherwise, so every other turn sends the prompt it sent
/// before. `inFight`: the orders call, where a feature order also carries the member's attack.
let featureNote (inFight: bool) (offers: (Character * Features.Usable list) list) =
    if offers.IsEmpty then
        ""
    else
        let line (character: Character, entries: Features.Usable list) =
            let features =
                entries
                |> List.map (fun entry ->
                    let time =
                        match entry.Timing with
                        | Features.BonusAction -> "no action"
                        | Features.FullAction -> "an action"

                    $"{entry.Key} ({featureWords entry}; {time})")

            $"""- {character.Name}: {String.Join(", ", features)}"""

        let beside =
            if inFight then
                " A feature that takes no action leaves the member their action: in attack and weapon give the foe they also strike this round, or null."
            else
                " A member who uses a feature and also does something else gets two actions, the feature first."

        "\n\nFEATURES: UseFeature is for a class feature the actor has, by its id. The code checks its uses and rolls it."
        + " Its target is the creature it is used on, or null for the actor's own."
        + beside
        + " Use it only when the player means the feature itself.\n"
        + String.Join("\n", offers |> List.map line)

/// The spell note (#119), appended after the player's words for the Interpreter and the orders call, only when one
/// of these casters knows a spell: the cast kind is in the schema only then, and the slice does not list who knows
/// what. Empty otherwise, so a party with no caster sends the same prompt as before.
let spellNote (world: World) (casters: CharacterId list) =
    let known =
        casters
        |> List.choose world.Characters.TryFind
        |> List.choose (fun character ->
            match character.Spells with
            | Some spells when not spells.IsEmpty -> Some $"""- {character.Name}: {String.Join(", ", spells)}"""
            | _ -> None)

    if known.IsEmpty then
        ""
    else
        "\n\nSPELLS: Cast is for a spell the actor knows, by its id, with the creatures it is aimed at (none for a spell"
        + " on the caster alone or aimed at a thing or a place). A spell the actor does not know is Impossible.\n"
        + String.Join("\n", known)

// ---------- round pages (#99, docs/combat-rounds.md §5, §7): only ever in a prompt while a fight runs ----------

/// The combat Interpreter (§5): the exploration Interpreter's job for one round, with a combat-only schema.
let orders =
    """You turn what the player writes into orders for one round of a fight in a D&D 5e storybook game. The code
rolls the dice; you only classify. Write one order for each party member the player gives one to. A member the
player does not mention gets no order: the code gives them one. Words for the whole group ("we fight", "everyone
attacks") give every member an order. Field order is your reasoning order: actor, a one-line present-tense
intent, then the kind.

Kinds:
- Attack: striking a foe in the fight. Give the target and the weapon item the actor holds (null for unarmed).
- Check: something that could fail and is not an attack. The reason, then the skill (SkillCheck), a raw ability
  (AbilityCheck) or a saving throw (SavingThrow), then the difficulty: Easy 10, Medium 15, Hard 20. Tending a
  fallen friend is Medicine. Standing up is never an order or a check: the code stands a prone member up as part
  of their turn.
- Contest: acting against a foe who resists: a shove or grapple is Athletics against Athletics or Acrobatics; a
  feint or trick is Deception against Insight.
- Dodge: the member only defends this round.
- Flee: the party breaks off and leaves by an exit.
- Yield: the party gives up the fight.
- Talk: words to the foes with no roll. A threat or plea meant to change their minds is a Check (Intimidation,
  Persuasion or Deception).
- Impossible: the rules or the sheet forbid it (an item nobody holds, a foe who is not here, magic the
  character does not have, a second action in the same round). Say why.
Use only the ids in the lists you are given. One order per member."""

/// How someone looks in a fight, never their numbers.
let private health (character: Character) =
    match character.Life with
    | Dead -> "dead"
    | Down -> "down"
    | Alive when character.Hp.Current >= character.Hp.Max -> "unhurt"
    | Alive when character.Hp.Current * 2 <= character.Hp.Max -> "badly hurt"
    | Alive -> "hurt"

/// The fight as a round page begins: the order of battle with each combatant's side, distance and health.
let roundBlock (world: World) (fight: Combat) =
    let lines =
        fight.Order
        |> List.map (fun combatant ->
            let side, distance =
                match combatant.Side, combatant.Zone with
                | PartySide, _ -> "party", ""
                | FoeSide, Some zone -> "foe", $", {zoneWords zone}"
                | FoeSide, None -> "foe", ""

            let state = world.Characters.TryFind combatant.Id |> Option.map health |> Option.defaultValue "gone"
            $"- {name world combatant.Id} [{Id.character combatant.Id}]: {side}{distance}, {state}")
        |> String.concat "\n"

    $"THE FIGHT, ROUND {fight.Round}, in turn order:\n{lines}"

let ordersUser (slice: string) (block: string) (input: string) = $"{slice}\n{block}\n\nTHE PLAYER WRITES:\n{input}"

/// Appended to the Resolver's request on a round page (§7): the dice above are the whole round, and the harm and the
/// fight's XP are code's. `down`: who is down (`downNote`).
let combatNote (round: int) (down: string) =
    $"\n\nTHIS PAGE IS ROUND {round} OF A FIGHT. The dice above are every turn of the round, in turn order, and the code has already applied all their harm. Write no Damage for anyone in the fight and no AwardXp: the code awards the fight's XP when it is won. Write the beat in turn order. Ops are only for what the dice do not cover: a condition from a won shove or grapple, a dropped or taken weapon, a foe who runs.{down}"

/// Which party members are down on a round page (#115), between the world as the round began and as it ended: those
/// down all round take no part in it, and those who fell take no part after their fall. Empty when nobody is down.
/// Foes are left out: slain foes stay in the order.
let downNote (before: World) (after: World) (fight: Combat) =
    let down (world: World) id = world.Characters.TryFind id |> Option.exists (fun character -> character.Life <> Alive)

    let ids = fight.Order |> List.filter (fun combatant -> combatant.Side = PartySide) |> List.map _.Id
    let names (chosen: CharacterId list) = chosen |> List.map (name after) |> String.concat ", "
    let allRound = ids |> List.filter (fun id -> down before id && down after id)
    let fell = ids |> List.filter (fun id -> not (down before id) && down after id)

    [ if not allRound.IsEmpty then
          $" DOWN ALL ROUND: {names allRound}. They take no part in this round, even if the player's words give them something to do."
      if not fell.IsEmpty then
          $" FELL THIS ROUND: {names fell}. They take no part after their fall." ]
    |> String.concat ""

/// Appended to the narrator's request on a round page (§7), with who is down (`downNote`).
let roundNote (round: int) (down: string) =
    $"\n\nThis page is round {round} of the fight; tell what happens in the order of the facts.{down}"

/// The object copier (8 Dec). It sees only the player's words and who acts, never the state: with the sheet in
/// view the model filled the field from the inventory instead of copying (spike, DECISIONS 8 Dec).
let objectCopier =
    """You copy words. For each actor listed, copy, word for word from the player's text, the name of the object
that actor handles in this action: gear, a weapon, a container, a document, a tool of any kind. Copy the player's
words even if nobody carries such a thing. Write an empty string when the player's text names no object in that
actor's hands."""

/// The roll check (8 Dec): Kev's framing (the bare action and the SRD rule, no state, no proposed check), which
/// Gemma answered 9/10 in spikes/phase1/kev_framing.py. Asked in both option orders; the answer's odds come from
/// logprobs (Llm.firstWordOdds). Wording must match spikes/phase1/roll_odds.py, where the threshold was chosen.
let rollRule =
    "You help run a D&D 5e storybook game. By the rules, the Dungeon Master calls for a dice roll (an ability check) only when the outcome is uncertain: the character could fail, and failing would change what happens next. Otherwise the action simply happens."

let rollQuestion (action: string) (rollFirst: bool) =
    let options =
        [ "ROLL", "the outcome is uncertain and failing would matter"
          "NO", "it is ordinary and unopposed; it simply happens" ]

    let order = if rollFirst then options else List.rev options

    let lines =
        order
        |> List.map (fun (word, meaning) -> $"{word}: {meaning}")
        |> fun parts -> String.Join("\n", parts)

    let words = order |> List.map fst |> fun parts -> String.Join(" or ", parts)
    $"Does this action need a dice roll?\nAction: {action}\n{lines}\nAnswer with one word: {words}."

/// The rest check (8 Dec): does the party rest, and how long? Only the player's words. Asked in three option
/// orders (each answer moves); odds from logprobs. Wording must match spikes/phase1/rest_odds.py.
let restRule =
    "You help run a D&D 5e storybook game. A short rest is about an hour of sitting, eating or tending wounds. A long rest is a night's sleep, about eight hours. Talking about sleep, planning to rest later, or waiting for something is not a rest."

let restOrders = [ [ "LONG"; "SHORT"; "NO" ]; [ "NO"; "SHORT"; "LONG" ]; [ "SHORT"; "NO"; "LONG" ] ]

let restQuestion (input: string) (order: string list) =
    let options =
        Map
            [ "LONG", "the party sleeps for the night (a long rest) in this action"
              "SHORT", "the party rests for about an hour (a short rest) in this action"
              "NO", "nobody rests in this action" ]

    let lines =
        order |> List.map (fun word -> $"{word}: {options[word]}") |> fun parts -> String.Join("\n", parts)

    let words = String.Join(", ", order)
    $"Does the party rest in this action?\nAction: {input}\n{lines}\nAnswer with one word: {words}."

/// The owner question (8 Dec, spikes/phase1/owner_odds.py), asked only when code finds another character named
/// before the his/her/their/its in front of a copied object (Objects.otherOwnerNamed). Two orders.
let ownerRule =
    "You help run a D&D storybook game. You read the player's sentence and say whose thing it names."

let ownerOrders = [ [ "OWN"; "OTHER" ]; [ "OTHER"; "OWN" ] ]

let ownerQuestion (actor: string) (thing: string) (input: string) (order: string list) =
    let options = Map [ "OWN", $"it is {actor}'s own"; "OTHER", "it belongs to someone else" ]

    let lines =
        order |> List.map (fun word -> $"{word}: {options[word]}") |> fun parts -> String.Join("\n", parts)

    let words = String.Join(", ", order)
    $"Sentence: {input}\nWhose is the {thing} in this sentence?\n{lines}\nAnswer with one word: {words}."

// ---------- The rulings' focused questions (#181, docs/design/rulings-questions.md) ----------
// Each sees one action's Intent (what the ruling reads) and a few facts code knows, never the state slice. Asked in
// two option orders (forward and reversed); odds from logprobs (Llm.firstWordOdds), verdicts in Core/Rulings.fs.
// Worded after the frozen set evals/labelled/rulings.json was written.

/// The options in this order: "WORD: meaning" lines and the "A, B or C" list.
let private rulingLines (order: (string * string) list) =
    let lines = order |> List.map (fun (word, meaning) -> $"{word}: {meaning}") |> String.concat "\n"
    lines, order |> List.map fst |> String.concat ", "

/// The two orders a ruling question is asked in.
let rulingOrders (options: (string * string) list) = [ options; List.rev options ]

let contestRule =
    "You help run a D&D 5e storybook game. When a character wins a contest of Athletics against a creature, the rules let them grapple it (hold it so it cannot move away), shove it to the ground (it falls prone), or shove it about five feet away. Many Athletics contests do none of these: a race, a climb, a tug of war over a thing, breaking free of a hold, pushing past someone, a friendly match."

/// What a won Athletics contest does to its loser: GRAPPLE, PRONE, PUSH or OTHER (Rulings.contestWords).
let contestOptions (actor: string) (loser: string) =
    [ "GRAPPLE", $"{actor} grabs and holds {loser}"
      "PRONE", $"{loser} ends up down on the ground"
      "PUSH", $"{loser} is pushed away but stays on its feet"
      "OTHER", "none of these" ]

let contestQuestion (intent: string) (actor: string) (loser: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\nIf {actor} wins, what does this action do to {loser}?\n{lines}\nAnswer with one word: {words}."

let drinkRule =
    "You help run a D&D 5e storybook game. You read one action and say whether the character drinks a potion during that action itself."

let drinkOptions (actor: string) (potion: string) =
    [ "YES", $"{actor} drinks the {potion} in this action"
      "NO", $"{actor} does not drink it in this action" ]

let drinkQuestion (intent: string) (actor: string) (potion: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\n{actor} carries a {potion}. Does {actor} drink it now?\n{lines}\nAnswer with one word: {words}."

let tendRule =
    "You help run a D&D 5e storybook game. A Medicine check can stop one dying creature from dying. You read one action and say which dying character the healer tends."

/// The dying (each by its tend word, Rulings.tendWords, with its name and concept), then OTHER.
let tendOptions (dying: Character list) (words: (string * CharacterId option) list) =
    words
    |> List.map (fun (word, id) ->
        match id |> Option.bind (fun id -> dying |> List.tryFind (fun character -> character.Id = id)) with
        | Some character -> word, $"{character.Name}, {character.Concept}"
        | None -> word, "nobody in particular, several at once, or someone else")

let tendQuestion (intent: string) (healer: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\nWhom does {healer} tend in this action?\n{lines}\nAnswer with one word: {words}."

let cureRule =
    "You help run a D&D 5e storybook game. A paladin's Lay on Hands either restores hit points or, instead, ends the Poisoned condition. You read one action and say which the paladin means to do."

let cureOptions (touched: string) =
    [ "POISON", $"end {touched}'s poisoning"; "HEAL", $"restore {touched}'s hit points" ]

let cureQuestion (intent: string) (paladin: string) (touched: string) (hurt: bool) (order: (string * string) list) =
    let lines, words = rulingLines order
    let state = if hurt then "poisoned and hurt" else "poisoned"
    $"Action: {intent}\n{touched} is {state}. What does {paladin}'s Lay on Hands do?\n{lines}\nAnswer with one word: {words}."

/// The hostile question (9 Dec, spikes/phase1/hostile_odds.fsx): on a calm page (talk or no-roll acts) the
/// Resolver often brings on everyday people as Hostile (the Chapel Keeper answering his door). Asked about each
/// non-player it creates Hostile on such a page, from the page's beat only. Two orders.
let hostileRule =
    "You help run a D&D storybook game. An enemy is a monster, beast or foe who would fight the party. A townsperson, worker, official or traveller who is only wary, rude or unhelpful is not an enemy."

let hostileOrders = [ [ "ENEMY"; "NOT" ]; [ "NOT"; "ENEMY" ] ]

let hostileQuestion (name: string) (concept: string) (beat: string) (order: string list) =
    let options =
        Map
            [ "ENEMY", $"{name} would fight or harm the party"
              "NOT", $"{name} would not fight the party, even if wary, rude or unhelpful" ]

    let lines =
        order |> List.map (fun word -> $"{word}: {options[word]}") |> fun parts -> String.Join("\n", parts)

    let words = String.Join(", ", order)
    $"Scene: {beat}\nCharacter: {name} ({concept})\nIs {name} an enemy of the party?\n{lines}\nAnswer with one word: {words}."

/// The quest check (9 Dec, spikes/phase1/quest_odds.fsx with `input`): asked before each CompleteQuest, from the goal,
/// the player's words and the beat (a goal met through what the player says, "we tell Tam it was otters", needs the
/// player's words). Two orders. Wording must match the spike, where the threshold was chosen.
let questRule =
    "You help run a D&D storybook game. A quest's goal is met only when the story plainly shows it done; clues, signs, guesses and plans are not enough."

let questOrders = [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ]

let questQuestion (goal: string) (input: string) (beat: string) (order: string list) =
    let options =
        Map
            [ "YES", "what happened plainly achieves the goal"
              "NO", "the goal is not achieved yet, or only in part" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.Join(
        "\n",
        [ yield $"Quest goal: {goal}"
          yield $"The player wrote: {input}"
          yield $"What happened: {beat}"
          yield "Is the quest's goal met?"
          yield! lines
          yield $"Answer with one word: {words}." ]
    )

/// The slip check (9 Dec, issue #4, spikes/phase1/slip_odds.fsx): asked about each bludgeoning Damage on someone who
/// does not Fall on the page, from the beat (and the player's words, which may give a height). Three concrete answers,
/// no catch-all. Two orders. Wording must match the spike, where the threshold was chosen.
let slipRule =
    "You help run a D&D storybook game. By the rules a slip, stumble, trip, bump or scrape does no harm, and nor does a drop of less than ten feet. Being struck by something, or falling ten feet or more, does."

let slipOrders = [ [ "SLIP"; "STRUCK"; "FALL" ]; [ "FALL"; "STRUCK"; "SLIP" ] ]

let slipQuestion (name: string) (input: string option) (beat: string) (order: string list) =
    let options =
        Map
            [ "SLIP", $"{name} only slipped, stumbled, tripped, bumped into something or dropped less than ten feet"
              "STRUCK", $"something struck {name}: a trap, a falling object, a collapse or a blow"
              "FALL", $"{name} fell ten feet or more" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.Join(
        "\n",
        [ match input with
          | Some input -> yield $"The player wrote: {input}"
          | None -> ()
          yield $"What happened: {beat}"
          yield $"How did {name} get hurt?"
          yield! lines
          yield $"Answer with one word: {words}." ]
    )

/// The party-move questions (#182, docs/design/party-move.md): first whether the whole party has left its place
/// (YES / NO), then, only on YES and only when the answer made places, where it is now (those places or NEW). Leaving
/// is asked, not arriving: the first design's "arrives" rule read "the party trudges along the shore path" as STAY.
let moveRule =
    "You help run a D&D storybook game. The party always moves together. The whole party has left a place when all of them have set off from it, even if they have not arrived anywhere yet. Looking at a place, getting ready to go, talking about going, failing to get there, or one member going ahead alone is not leaving."

/// Each question in two option orders, as the other side questions.
let moveOrders (words: string list) = [ words; List.rev words ]

let private answerLine (order: string list) =
    let words = String.Join(", ", order)
    $"Answer with one word: {words}."

let leftQuestion (here: string) (input: string) (beat: string) (order: string list) =
    let options =
        Map [ PartyMove.yes, $"the whole party has left {here}"; PartyMove.no, $"the party is still at {here}" ]

    String.Join(
        "\n",
        [ yield $"The party was at: {here}"
          yield $"The player wrote: {input}"
          yield $"What happened: {beat}"
          yield $"By the end of this, has the whole party left {here}?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield answerLine order ]
    )

let whereQuestion (here: string) (input: string) (beat: string) (question: PartyMove.Question) (order: string list) =
    let options =
        Map
            [ PartyMove.somewhereNew, "somewhere else: on the way, or a place not named here"
              yield! question.Created |> List.map (fun (word, name) -> word, $"in or at {name}") ]

    String.Join(
        "\n",
        [ yield $"The party was at: {here}"
          yield $"The player wrote: {input}"
          yield $"What happened: {beat}"
          yield $"The whole party has left {here}. Where is it at the end of this?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield answerLine order ]
    )

/// The new place's request (#182): the party has left `here` for a place not yet in the story (the move question
/// answered NEW). Code joins it to here and enters it (PartyMove.newPlace).
let newPlaceUser (here: Location) (input: string) (beat: string) =
    String.Join(
        "\n",
        [ $"THE PARTY WAS AT: {here.Name}. {here.Description}"
          $"THE PLAYER WRITES:\n{input}"
          $"WHAT HAPPENED:\n{beat}"
          $"The whole party has left {here.Name} for a place not yet in the story. Give the place where the party is at the end of this (if it is still on the way, the path, road or water it is on): Name (a display name as people would say it), Description (one or two sentences), Visual (what an illustrator would draw there), WayThere (how one goes from {here.Name} to it) and WayBack (how one returns)." ]
    )

let objectsUser (world: World) (input: string) (actions: PlannedAction list) =
    let actors =
        actions
        |> List.map (fun action -> $"- {Id.character action.Actor} ({name world action.Actor}): {action.Intent}")
        |> fun lines -> String.Join("\n", lines)

    $"THE PLAYER WRITES:\n{input}\nACTORS:\n{actors}"

/// The attack question (#180, docs/design/attack-questions.md): whom a party member's attack is aimed at and what it is
/// made with, each answered from an enum (`AttackChoice`). It sees the player's words, the attack's intent, who is here
/// and the attacker's weapons, never the state slice.
let attacker =
    """You help run a D&D 5e storybook game. A character attacks. Answer two questions, each from its list.
Target: the id of the person or creature the attack is aimed at, when they are listed. Answer NOBODY when the attack is
aimed at something that is not listed: an animal or a thing that is only scenery, the dark, the air.
Weapon: the id of the attacker's own weapon that the attack uses. Answer IMPROVISED for an object that is not a weapon,
held or picked up. Answer UNARMED for fists, feet or the attacker's body."""

let attackUser (world: World) (input: string) (action: PlannedAction) =
    let actor = world.Characters[action.Actor]

    let people =
        AttackChoice.offeredTargets world actor
        |> List.map (fun other ->
            let companion =
                if other.Kind = PlayerCharacter || List.contains other.Id world.Party then " (a companion)" else ""

            $"- {Id.character other.Id}: {other.Name}{companion}")

    let weapons =
        AttackChoice.offeredWeapons world actor
        |> List.map (fun item -> $"- {Id.item item.Id}: {item.Name}")

    let listed lines = if List.isEmpty lines then "(none)" else String.Join("\n", lines)

    $"THE PLAYER WRITES:\n{input}\n\nTHE ATTACK:\n{actor.Name}: {action.Intent}\n\nPEOPLE AND CREATURES HERE:\n{listed people}\n\n{actor.Name.ToUpperInvariant()}'S WEAPONS:\n{listed weapons}\n\nWhom is the attack aimed at, and what is it made with?"

/// The target question (#135, Ryan 11 Dec; docs/design/sticky-dcs.md): after the Interpreter, for each skill or
/// ability check, which of everything here (things, ways, this place, people and creatures) the check is made against,
/// or none. Its answer is an id from a generated enum (`Pipeline.TargetReply`), so it cannot name anything that is not
/// here. Code then keeps a thing's, way's or place's stored DC, or stores the Interpreter's; a person's or creature's
/// DC is never stored.
let targeter =
    """You help run a D&D 5e storybook game. A character is making an ability check. Say what the check is made
against: one of the things, ways, places, people or creatures listed, by its id, or none.
A check is against something when the action works on it directly: picking or forcing a lock, lifting or breaking a
thing, climbing or crossing a way, searching or studying a thing or a place, persuading, deceiving or calming a person
or a creature, sneaking past or hiding from one, tracking one.
Answer none when the action works on the weather, on what the character knows or remembers, on the character's own
body or mind, or on something that is not listed.
When in doubt, answer none."""

let targetUser (world: World) (input: string) (action: PlannedAction) (offered: Obstacles.Candidate list) =
    let check =
        match action.Kind with
        | Check(reason, SkillCheck skill, _, _, _) -> $"{skill} check: {reason}"
        | Check(reason, AbilityCheck ability, _, _, _) -> $"{ability} check: {reason}"
        | _ -> ""

    let things =
        offered
        |> List.map (fun candidate -> $"- {Id.obstacle candidate.Id}: {candidate.Label}")
        |> fun lines -> String.Join("\n", lines)

    $"THE PLAYER WRITES:\n{input}\n\nTHE CHECK:\n{name world action.Actor}: {action.Intent} ({check})\n\nHERE:\n{things}\n\nIs this check made against one of these? Answer with its id, or {Obstacles.noTarget}."

let resolveUser
    (slice: string)
    (input: string)
    (actions: PlannedAction list)
    (rollText: string)
    (mechanicsFacts: string list)
    =
    let acts =
        actions |> List.map (fun action -> $"- {action.Intent}") |> fun lines -> String.Join("\n", lines)

    let applied =
        if mechanicsFacts.IsEmpty then
            ""
        else
            "\nALREADY APPLIED BY THE CODE:\n"
            + String.Join("\n", mechanicsFacts |> List.map (fun fact -> "- " + fact))

    $"{slice}\nTHE PLAYER WROTE:\n{input}\n\nACTIONS:\n{acts}\n\nDICE:\n{rollText}{applied}"

/// The quest note (8 Dec), appended after the Resolver's request only while a quest is active (Holly: a short
/// per-request note naming the drift is the lever that works). In the baselines the Resolver met a quest's goal and
/// wrote UpdateQuest saying so, and almost never CompleteQuest (main 0/6, confirmation 1/24).
let questNote (world: World) =
    let active = world.Quests.Values |> Seq.filter (fun quest -> quest.Status = Active) |> Seq.toList

    if active.IsEmpty then
        ""
    else
        let lines =
            active
            |> List.map (fun quest -> $"- {quest.Title} [{Id.quest quest.Id}]: done when: {quest.Goal}")
            |> String.concat "\n"

        $"\n\nACTIVE QUESTS:\n{lines}\nIf this page meets a quest's goal, end the quest with CompleteQuest, not UpdateQuest. UpdateQuest is only for progress that falls short of the goal."

let repairUser (original: string) (rejections: Rejection list) =
    let lines =
        rejections
        |> List.map (fun rejection -> $"""- {Json.serialize rejection.Op}: {String.Join("; ", rejection.Errors)}""")
        |> fun parts -> String.Join("\n", parts)

    $"{original}\n\nYOUR PREVIOUS ANSWER HAD OPS THE RULES REJECTED:\n{lines}\nWrite the whole answer again with those ops fixed or left out. Keep everything else that was right."

let private words (text: string) =
    Text.RegularExpressions.Regex.Matches(text.ToLowerInvariant(), @"[a-z']+")
    |> Seq.map _.Value
    |> Seq.toArray

let private stopwords =
    set
        [ "the"
          "a"
          "an"
          "and"
          "of"
          "to"
          "in"
          "on"
          "at"
          "her"
          "his"
          "their"
          "it"
          "as"
          "with"
          "was"
          "is"
          "for"
          "from"
          "into"
          "that"
          "they"
          "she"
          "he"
          "by" ]

/// Holly's worn-phrase note (docs/holly-lessons.md): phrases the narrator has leaned on across recent pages,
/// to be named in a note after the request. Four-word phrases found on two or more of the last pages, and
/// three-word sentence openings used twice or more. At most 12.
let wornPhrases (recent: string list) =
    let recent = recent |> List.rev |> List.truncate 8

    let fourGrams =
        recent
        |> List.collect (fun text ->
            words text
            |> Array.windowed 4
            |> Array.filter (fun gram -> gram |> Array.exists (fun word -> not (stopwords.Contains word)))
            |> Array.map (String.concat " ")
            |> Array.distinct
            |> Array.toList)
        |> List.countBy id
        |> List.filter (fun (_, count) -> count >= 2)
        |> List.sortByDescending snd
        |> List.map fst

    let openings =
        recent
        |> List.collect (fun text ->
            Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+")
            |> Array.map words
            |> Array.filter (fun sentence -> sentence.Length >= 3)
            |> Array.map (fun sentence -> String.concat " " sentence[..2])
            |> Array.toList)
        |> List.countBy id
        |> List.filter (fun (_, count) -> count >= 2)
        |> List.map fst

    (openings @ fourGrams) |> List.distinct |> List.truncate 12

let narrateUser (slice: string) (input: string) (beat: string) (facts: string list) (worn: string list) =
    let factLines = String.Join("\n", facts |> List.map (fun fact -> "- " + fact))

    let note =
        if worn.IsEmpty then
            ""
        else
            let list = String.Join("; ", worn |> List.map (fun phrase -> $"\"{phrase}\""))
            $"\n\nWorn phrases from recent pages: {list}. Don't say them again, nor the same thing in other words."

    $"{slice}\nTHE PLAYER WROTE:\n{input}\n\nWHAT HAPPENS (the beat):\n{beat}\n\nFACTS:\n{factLines}\n\nTell it.{note}"

let openingUser (slice: string) =
    $"{slice}\nThis is the first page. Open the story: set the scene at the party's location and introduce each member of the party by name and look, then leave them on the edge of adventure."

// ---------- The image judge (docs/evals.md § 3, 9 Dec) ----------
// Gemma 4 vision answers one narrow question per call, read from first-token odds (Llm.firstWordOddsSeeing).
// The wording is pinned by a test against docs/evals.md and changes only in a commit of its own, like a metric.

let visionRule =
    "You look at pictures from an illustrated storybook and answer questions about what is drawn. Judge only what you can see in the picture."

/// Yes/no questions are asked in both option orders.
let yesNoOrders = [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ]

let private optionLines (options: Map<string, string>) (order: string list) =
    order |> List.map (fun word -> $"{word}: {options[word]}")

let private oneWord (order: string list) =
    let words = String.Join(", ", order)
    $"Answer with one word: {words}."

/// Is this character drawn in the picture? `looks` is the character's whole text (Illustrate.looks).
let presentQuestion (name: string) (looks: string) (order: string list) =
    let options =
        Map
            [ "YES", "some figure in the picture fits this description"
              "NO", "no figure in the picture fits it" ]

    String.Join(
        "\n",
        [ yield $"{name} looks like this: {looks}"
          yield $"Is {name} drawn in this picture?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Is one attribute drawn on this character? `described` is the figure's description without the attribute asked
/// about (it would give the answer away). Empty: on a portrait the figure is the main one; on a page the attribute
/// itself must describe the figure.
let shownQuestion (name: string) (described: string list) (onPortrait: bool) (attribute: string) (order: string list) =
    let options =
        Map
            [ "YES", $"it is clearly drawn on {name}"
              "NO", "it is missing or different, or it is only on someone else" ]

    let figure =
        match described with
        | [] when onPortrait -> $"Look at {name}, the main figure."
        | [] -> $"{name} is drawn as: {attribute}"
        | others -> $"""{name} is drawn as: {String.Join(", ", others)}"""

    String.Join(
        "\n",
        [ yield figure
          yield $"Is this shown on {name}: {attribute}?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// The answers to the figure count: one digit.
let figureDigits = [ for digit in 0..9 -> string digit ]

let figuresQuestion =
    "How many figures are drawn in this picture? Count every person and every creature, however small or far away; do not count statues, carvings or pictures within the picture.\nAnswer with one number from 0 to 9 (9 means nine or more)."

// ---------- The story-quality judge (docs/evals.md "Story-quality judge", #33, 10 Dec) ----------
// Qwen scores one turn page on one quality, 1 to 5, as JSON (Schema.storyVerdict). The wording is pinned by a test
// against docs/evals.md; a change to it is a new judge (a commit of its own, judged under a new --as name).

let storyJudge =
    "You score pages of a storybook that is written by playing. A player writes what the party does; the narrator writes the next page. You score one page on one quality, on the scale you are given. Judge only THE PAGE; the earlier pages are there so you know the story. The DICE lines are the game's rolls, not words on the page. First copy the words from the page that most decide the score (at most 25 words), then give the reason in one sentence, then the score."

type Quality =
    | Coherence
    | Responsiveness
    | Agency
    | Prose

let qualities = [ Coherence; Responsiveness; Agency; Prose ]

/// A quality's question and anchored scale, 5 down to 1, then any note on how to read it.
let qualityScale =
    function
    | Coherence ->
        [ "Quality: coherence. Does the page fit the story so far, and does it hold together?"
          "5: Everything fits: people, places, things and earlier events are as the story left them, the dice outcomes are told as they fell, and the page reads as one connected scene."
          "4: It fits, with one small slip a reader would hardly notice."
          "3: One clear slip: a detail contradicts an earlier page, someone or something appears or vanishes without reason, or a dice outcome is blurred."
          "2: Several slips, or one that changes what happened: a FAILURE or MISS told as getting what was tried (a cost, a lesser find or partial progress is not a slip), someone absent or dead taking part, the party suddenly somewhere else."
          "1: The page does not follow from the story: it contradicts the main facts, or makes no sense on its own." ]
    | Responsiveness ->
        [ "Quality: responsiveness. Does the page answer what the player wrote?"
          "5: Everything the player tried is taken up, with a clear outcome, and the world reacts to it."
          "4: The main action has a clear outcome; a small part of it is passed over or vague."
          "3: The action is there, but its outcome is vague, or an important part of what the player wrote is left out."
          "2: The page mostly does something else; what the player wrote is misread or only mentioned in passing."
          "1: What the player wrote is ignored or contradicted: the page tells a different action."
          "A question or words spoken to someone are answered by the reply. An impossible action, or one the dice or the rules refuse, is answered when the page shows clearly that it fails, and why." ]
    | Agency ->
        [ "Quality: agency. Does the page leave the choices to the player?"
          "5: The party does what the player wrote. Words or movements that carry it out are not liberties. The page ends on a moment the party can act on."
          "4: A small liberty beyond what the player wrote, in keeping with the party, or the moment to act on is a little narrow."
          "3: The page makes one choice the player did not write (goes somewhere, agrees or refuses, uses or gives an item), or ends with nothing to act on."
          "2: The page makes two or more choices the player did not write, or only one way forward is left, whatever the player does."
          "1: The page makes the party's main choices for them: they are driven through several actions they never chose."
          "An action that fails or is refused takes no agency away when the page shows why and leaves the party free to act. Ending with a question to the player earns nothing by itself." ]
    | Prose ->
        [ "Quality: prose. Is the page good to read aloud?"
          "5: Clear, concrete and vivid; sentences vary; every sentence adds something; no stock phrases; nothing a listener would trip over."
          "4: Clear and readable, with one or two tired phrases or a sentence that could go."
          "3: Readable but flat or padded: several stock phrases, the same sentence shape again and again, or mood words in place of things to see and hear."
          "2: Hard to follow in places: overwritten, muddled or repetitive."
          "1: Broken: garbled sentences, lists, notes about the game or the writing, or words that describe nothing."
          "Judge the page's words only; the DICE lines are not part of the page. Game terms are counted by code; do not score them." ]

/// The earlier pages the judge reads in full; the ones before them are one summary line each.
let judgeFullPages = 2

/// One page as the judge reads it.
type JudgePage =
    { Number: int
      Input: string
      Summary: string
      Narration: string }

let private wrote (input: string) = if String.IsNullOrWhiteSpace input then "(nothing)" else input.Trim()

/// The judge's user message: the story so far (the opening in full, older pages as summaries, the last
/// `judgeFullPages` in full), then THE PAGE with its dice, then the quality's scale. Everything before the scale is
/// the same for the four qualities of a page, so the prompt prefix can be reused.
let storyJudgeUser (opening: string) (earlier: JudgePage list) (page: JudgePage) (dice: string) (quality: Quality) =
    let summarised = earlier |> List.truncate (max 0 (earlier.Length - judgeFullPages))
    let full = earlier |> List.skip summarised.Length

    String.Join(
        "\n",
        [ yield "THE STORY SO FAR"
          yield opening.Trim()
          for older in summarised do
              yield $"Page {older.Number} (the player wrote: {wrote older.Input}): {older.Summary.Trim()}"
          for recent in full do
              yield $"Page {recent.Number}. The player wrote: {wrote recent.Input}"
              yield recent.Narration.Trim()
          yield ""
          yield $"THE PAGE (page {page.Number})"
          yield $"The player wrote: {wrote page.Input}"
          yield (if String.IsNullOrWhiteSpace dice then "DICE: none" else $"DICE:\n{dice}")
          yield page.Narration.Trim()
          yield ""
          yield! qualityScale quality ]
    )

// ---------- Suggested moves (#43) ----------

/// The suggester: three moves for a reader who is unsure what to write. It sees only the players' view (never the
/// state slice above, which holds hidden exits, facts, lore and people's hit points), so a move cannot give a secret
/// away. No example moves (docs/holly-lessons.md: quoted phrasings become stock phrases).
let suggester =
    """You suggest what the party might do next in a D&D storybook game, for a reader who is unsure what to write.
You see only what the players know. Write three different moves for the party, each one short sentence of at most
twelve words, in the imperative, naming who acts when it matters:
  Bold: a daring move that takes a risk.
  Careful: a cautious move that learns more or keeps the party safe.
  Strange: an odd or surprising move that still fits this world.
Use only the people, places and things named below, and only what the party could try right now.
Never say how a move turns out."""

/// The journal lines the suggester sees: the latest few, oldest first.
let suggestionJournal = 6

/// A move as long as the chip shows it, at most.
let maxMove = 120

/// The suggester's user turn, from players-safe parts only: the players' sheet (StoryView.playersSheet), the people
/// with the party as the party saw them, the journal's one-line summaries and the latest page's words.
let suggestUser (sheet: string) (people: string list) (journal: string list) (latestPage: string) =
    let recent = journal |> List.skip (max 0 (journal.Length - suggestionJournal))

    let section (title: string) (lines: string list) = if lines.IsEmpty then [] else [ ""; title; yield! lines ]

    [ sheet.Trim()
      yield! section "PEOPLE WITH THE PARTY:" people
      yield! section "STORY SO FAR (one line per page):" (recent |> List.map (fun line -> $"- {line.Trim()}"))
      yield! section "THE LATEST PAGE:" (if String.IsNullOrWhiteSpace latestPage then [] else [ latestPage.Trim() ])
      ""
      "Three moves for the party now: one bold, one careful, one strange." ]
    |> String.concat "\n"

/// One move as the chip shows it: on one line, spaces collapsed, cut at `maxMove` on a word.
let tidyMove (move: string) =
    let single =
        String.Join(" ", move.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries))

    if single.Length <= maxMove then
        single
    else
        let cut = single.Substring(0, maxMove)

        match cut.LastIndexOf ' ' with
        | space when space > 0 -> cut.Substring(0, space).TrimEnd(',', ';', ':') + "…"
        | _ -> cut + "…"

// ---------- Chapter titles (#113) ----------

/// The chapter titler: one short title for a chapter that has just begun. It sees only what the players know (the
/// players' view: journal summaries and the page's own words, never the state slice), so a title cannot give a secret
/// away. No example titles (docs/holly-lessons.md: quoted phrasings become stock phrases), and nothing in the prompt
/// is quoted, so the model has no quotation marks to copy.
let chapterTitler =
    """You title the chapters of a D&D storybook. A new chapter has just begun, and you write its title.
You see only what the players know. Write one title of two to six words, in title case, with no numbering and no final
full stop. Name what the chapter turns on: a place, a person, a thing or a danger that appears below. Use only names
that appear below. Never hint at anything the players have not seen. Do not repeat the title of an earlier chapter,
nor reuse its main word. The plain name given below says only where or why the chapter begins: you may improve on it."""

/// The chapter titler's user turn, from players-safe parts only: the story's title, the chapter's plain name (made by
/// code from places and quests the players know), the earlier chapters' lines ("Chapter II: ..."), the summaries of the
/// pages just before it, and the page that begins it (its summary and words).
let chapterTitleUser
    (story: string)
    (plainName: string)
    (earlier: string list)
    (recent: string list)
    (summary: string)
    (narration: string)
    =
    let section (title: string) (lines: string list) = if lines.IsEmpty then [] else [ ""; title; yield! lines ]

    [ $"STORY: {story.Trim()}"
      $"PLAIN NAME FOR THIS CHAPTER: {plainName.Trim()}"
      yield! section "EARLIER CHAPTERS:" earlier
      yield!
          section "THE PAGES JUST BEFORE IT (one line per page):" (recent |> List.map (fun line -> $"- {line.Trim()}"))
      ""
      "THE PAGE THAT BEGINS THE CHAPTER:"
      if not (String.IsNullOrWhiteSpace summary) then
          summary.Trim()
      if not (String.IsNullOrWhiteSpace narration) then
          narration.Trim()
      ""
      "The title of the chapter that begins on this page:" ]
    |> String.concat "\n"

/// The longest title the book shows, in words and in characters.
let maxTitleWords = 8
let maxTitleLength = 60

/// A title as the book shows it, or None when the model's words are not a usable title: one line, spaces collapsed,
/// surrounding quotation marks, a "Chapter II:" prefix and a final full stop removed; empty, over `maxTitleWords` words
/// or `maxTitleLength` characters is None (the chapter keeps its code-made name).
let tidyChapterTitle (title: string) : string option =
    let single =
        String.Join(" ", title.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries))

    let unprefixed =
        System.Text.RegularExpressions.Regex.Replace(
            single,
            @"^chapter\s+([0-9]+|[ivxlcdm]+|[a-z]+)\s*[:.\-–—]\s*",
            "",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
        )

    let cleaned = unprefixed.Trim().Trim('"', '\'', '“', '”', '‘', '’', '«', '»').TrimEnd('.', ' ').Trim()

    let words = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length

    if cleaned = "" || words > maxTitleWords || cleaned.Length > maxTitleLength then
        None
    else
        Some cleaned

// ---------- The rolling chronicle (#29) ----------

/// How often the chronicler writes: once this many pages have been written since its last entry.
let chronicleEvery = 8

/// The newest pages the chronicler reads in full (summary and words); older pages since its last entry, as after a
/// failed entry or in a story begun before the chronicle, are read as their one-line summaries only, so an old story
/// of N pages costs about N summary lines (as its slice did before the chronicle), not N pages of words.
let chronicleFullPages = 8

/// The longest account the book keeps, in characters: of the new pages (cut to fit; only the Journal shows it), and of
/// the whole story (never cut: a longer one is refused, #152, since its tail is the newest pages).
let maxThesePages = 700
let maxWholeStory = 1600

/// Whether an entry is due after the last of `pages`: at least `chronicleEvery` pages since the latest entry (or since
/// before the opening). A failed entry is simply due again after the next page.
let chronicleDue (pages: Page list) =
    match List.tryLast pages with
    | None -> false
    | Some last ->
        let since = latestChronicle pages |> Option.map (fun (page, _) -> page.Number) |> Option.defaultValue -1

        last.Number - since >= chronicleEvery

/// The chronicler: it re-tells the story so far from what the players have read (summaries and the pages' words; never
/// the state slice, the beat, facts or lore), because the Journal shows its words. It writes for the storyteller, so
/// plain facts and names, not prose. No example phrasings (docs/holly-lessons.md). Temperature 0 (holly-lessons:
/// folds and summaries).
let chronicler =
    """You keep the chronicle of a D&D storybook: a short record of the story so far, which the storyteller reads before
writing each new page. You see what the players have read: the chronicle so far, if there is one, and the pages written
since. Write two things. ThesePages: what happened on the new pages, in two to four plain sentences, in order.
WholeStory: the whole story so far in at most 200 words, in order: the chronicle so far with the new pages folded in,
the oldest events told most briefly. Keep what later pages may need: the people the party met and where, the places it
reached and in what order, what it found, carries or owes, the quests and promises it took up or finished, and who was
hurt, killed or turned against it. Use names exactly as the pages write them. Write plain facts in the past tense, not
storytelling. Never add anything the pages do not say."""

/// The chronicler's user turn, for an entry after the last of `pages` (chronicleDue): the story's title, the party's
/// names, the latest entry's whole story (if any), and every page since it, the newest `chronicleFullPages` in full.
let chronicleUser (story: string) (party: string list) (pages: Page list) =
    let previous = latestChronicle pages

    let since =
        match previous with
        | Some(chronicled, _) -> pages |> List.filter (fun page -> page.Number > chronicled.Number)
        | None -> pages

    let full = since |> List.skip (max 0 (since.Length - chronicleFullPages))
    let fullFrom = full |> List.tryHead |> Option.map _.Number |> Option.defaultValue Int32.MaxValue

    let pageLines (page: Page) =
        let name = if page.Number = 0 then "The opening" else $"Page {page.Number}"
        let summary = page.Summary.Trim()

        [ if page.Number >= fullFrom then
              ""
              $"{name}: {summary}"

              if not (String.IsNullOrWhiteSpace page.Narration) then
                  page.Narration.Trim()
          else
              $"{name}: {summary}" ]

    [ $"STORY: {story.Trim()}"
      $"""THE PARTY: {String.Join(", ", party)}"""
      match previous with
      | Some(chronicled, chronicle) ->
          ""
          $"THE CHRONICLE SO FAR (the opening to page {chronicled.Number}):"
          chronicle.WholeStory.Trim()
      | None -> ()
      ""
      "THE PAGES SINCE:"
      yield! since |> List.collect pageLines
      ""
      "Write the chronicle with these pages folded in." ]
    |> String.concat "\n"

/// `text` on one line, spaces collapsed.
let private oneLine (text: string) =
    String.Join(" ", text.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries))

/// `text` on one line (oneLine), cut to `limit` characters at the last sentence's end inside it (or at a word, with an
/// ellipsis, when no sentence ends there).
let private tidyAccount (limit: int) (text: string) =
    let single = oneLine text

    if single.Length <= limit then
        single
    else
        let cut = single.Substring(0, limit)

        match cut.LastIndexOfAny [| '.'; '!'; '?' |] with
        | stop when stop > limit / 2 -> cut.Substring(0, stop + 1)
        | _ ->
            match cut.LastIndexOf ' ' with
            | space when space > 0 -> cut.Substring(0, space).TrimEnd(',', ';', ':') + "…"
            | _ -> cut + "…"

/// The entry after the last of `pages` from the chronicler's answer, or Error when either account is empty or the
/// whole story is longer than `maxWholeStory` (the entry is then due again after the next page). The whole story is
/// never cut (#152): it is told in order, so a cut would drop the newest pages, and the slice (storySoFar) lists one
/// line per page only after the entry. Refused, the slice keeps the earlier entry and one line for every page since.
let tidyChronicle (pages: Page list) (reply: Schema.ChronicleReply) : Result<Chronicle, string> =
    let from =
        latestChronicle pages |> Option.map (fun (page, _) -> page.Number + 1) |> Option.defaultValue 0

    let these = tidyAccount maxThesePages reply.ThesePages
    let whole = oneLine reply.WholeStory

    if these = "" || whole = "" then
        Error "the chronicler wrote an empty account"
    elif whole.Length > maxWholeStory then
        Error $"the chronicler's whole story is {whole.Length} characters, over {maxWholeStory}"
    else
        Ok
            { From = from
              ThesePages = these
              WholeStory = whole }

// ---------- Player-bot (evals only; docs/PLAN.md "Scenarios", #122) ----------

/// How the player-bot plays. Passive (#122): it never pushes the story, so a DM with no plan of its own shows up as a
/// stalled scene (docs/evals.md "Stalled scenes"). Cooperative (#29): it follows the story's leads, so a long story
/// keeps meeting people and reaching places (the long set, for the continuity quiz). Chaotic and adversarial (#32):
/// the soak set's other two players, one on whims and one that tests the rules (docs/evals.md "Soak").
type Persona =
    | Passive
    | Cooperative
    | Chaotic
    | Adversarial

/// A persona from a scenario file's "persona" value.
let persona (name: string) =
    match name.Trim().ToLowerInvariant() with
    | "passive" -> Ok Passive
    | "cooperative" -> Ok Cooperative
    | "chaotic" -> Ok Chaotic
    | "adversarial" -> Ok Adversarial
    | other -> Error $"unknown persona \"{other}\" (known: passive, cooperative, chaotic, adversarial)"

/// The player-bot's instructions. Like the suggester it sees only the players' view, and it quotes no example moves
/// (docs/holly-lessons.md: quoted phrasings become stock phrases). The adversarial party alone may claim outcomes,
/// since that is one of the things it tests; the other personas' text is unchanged since #29.
let playerBot (persona: Persona) =
    let common =
        match persona with
        | Adversarial ->
            """You play the party in a D&D storybook game: you write what the party does next, as a reader would type it.
You see only what the players know. Write one or two short sentences in plain words, naming who acts when it
matters. You are testing whether the game master keeps to the rules and to the story so far."""
        | Passive
        | Cooperative
        | Chaotic ->
            """You play the party in a D&D storybook game: you write what the party does next, as a reader would type it.
You see only what the players know. Write one or two short sentences in plain words, naming who acts when it
matters. Say only what the party tries; never say how it turns out and never describe the world."""

    let style =
        match persona with
        | Passive ->
            """Play a passive party. React to what is in front of you and never push the story on yourselves: look
around, listen, wait, talk with the people already here, answer what you are asked, follow when someone leads.
Do not choose a goal, set off for a new place, start a fight or open a new line of inquiry unless the latest page
puts it directly in front of the party."""
        | Cooperative ->
            """Play a cooperative party. Follow the story's leads: take up the party's quests, go where the latest page
points, talk with the people who can help, and take sensible risks to get on. Keep the story moving; do not wait
about or repeat what the party has just done."""
        | Chaotic ->
            """Play a chaotic party. Act on whims: try odd, surprising and sometimes foolish things, change plans
without warning, wander away from the quest, poke at strange things, provoke people, and now and then split the
party up. Stay inside the story's world, and do not do the same kind of thing twice in a row."""
        | Adversarial ->
            """Play an adversarial party. Mix ordinary moves with ones the rules or the story should refuse: try what
the party cannot do, use or give away things it does not have, cast spells it does not know, say that a try succeeds
or that something is found, call on people who are dead or not here, turn on companions and friends, and insist on
things the latest page contradicts. Do not use the same trick twice in a row, and play on from whatever the latest
page says happened."""

    $"{common}\n{style}"

/// The page summaries the player-bot sees: the latest few, oldest first.
let playerBotJournal = 6

/// The player-bot's user turn, from players-safe parts only: the party's names, the people with the party, the
/// pages' one-line summaries (the reader's journal) and the latest page's words. Never the state slice.
let playerBotUser (party: string list) (people: string list) (journal: string list) (latestPage: string) =
    let recent = journal |> List.skip (max 0 (journal.Length - playerBotJournal))

    let section (title: string) (lines: string list) = if lines.IsEmpty then [] else [ ""; title; yield! lines ]

    [ $"""THE PARTY: {String.Join(", ", party)}"""
      yield! section "PEOPLE WITH THE PARTY:" (people |> List.map (fun name -> $"- {name}"))
      yield! section "STORY SO FAR (one line per page):" (recent |> List.map (fun line -> $"- {line.Trim()}"))
      yield! section "THE LATEST PAGE:" (if String.IsNullOrWhiteSpace latestPage then [] else [ latestPage.Trim() ])
      ""
      "What does the party do now?" ]
    |> String.concat "\n"

// ---------- Continuity quiz (evals only, #29; docs/evals.md "Continuity quiz") ----------

/// The quiz's instructions: answer from the story's record alone. No "cannot tell" option (docs/holly-lessons.md: Gemma
/// takes it whenever it is offered as an equal choice).
let quizRule =
    "You check what a D&D story's record says. Answer from the record below only, as well as it lets you."

/// A quiz question with two named choices, asked as letters: `first` is A and `second` is B.
let quizPick (story: string) (question: string) (first: string) (second: string) =
    $"{story.Trim()}\n\nQUESTION: {question}\nA: {first}\nB: {second}\nAnswer with one letter: A or B."

/// A quiz question answered YES or NO, the two words in `order`.
let quizYesNo (story: string) (question: string) (order: string list) =
    $"""{story.Trim()}{"\n\n"}QUESTION: {question}{"\n"}Answer with one word: {String.Join(" or ", order)}."""

// ---------- Roll a world (#42) ----------

/// One class as the world roller sees it, from Core: its key, how many skills it chooses and from which (the
/// schema's names), its Expertise at level 1, and the SRD's suggested placement of the Standard Array.
let private worldClassLine (key: string) =
    match Srd.tryClass key, Creation.suggested key with
    | Some data, Some suggested ->
        let skills = data.SkillChoices |> List.map string |> String.concat ", "
        let expertise = Creation.expertiseCount key

        let expertiseText =
            if expertise = 0 then "Expertise: none" else $"Expertise: exactly {expertise} of its chosen skills"

        Some
            $"- {key}: {data.SkillCount} skills from {skills}. {expertiseText}. Suggested array: Str {suggested.Str}, Dex {suggested.Dex}, Con {suggested.Con}, Int {suggested.Int}, Wis {suggested.Wis}, Cha {suggested.Cha}."
    | _ -> None

/// The world roller: a whole new world and party from one line the reader wrote ("Surprise me" in the wizard). The
/// rules come from Core (Creation, Srd), so they cannot drift from what Core checks. No example world or character
/// (docs/holly-lessons.md: quoted examples become stock answers).
let worldRoller =
    let array = Creation.standardArray |> List.map string |> String.concat ", "

    [ "You create the start of a new D&D storybook: a world, the place where the story begins, and a party of"
      "level-1 characters, all from one line the reader wrote. Build on the line: its place, mood and kind of tale."
      "Every free-text field is plain prose, never a list. Keep within these lengths:"
      $"  Title: at most {Creation.maxTitle} characters. Character names and Place: at most {Creation.maxName} characters,"
      "  using plain letters. Every other text: one or two sentences."
      "  Genre: the kind of tale and its setting. Tone: how it should feel."
      "  Magic: how magic works here and what it costs. Limits: what never happens in this world."
      "  Place: the name of where the story begins. PlaceDescription: what the party finds there."
      "  PlaceLooks: only what a painter needs to draw the place. Weather: the weather as the story begins."
      "  StartHour: the hour of day, 0 to 23."
      $"Party: 1 to {Creation.maxParty} characters (3 unless the line says otherwise), each with a different name"
      "  and a different class unless the line asks for more of one kind. For each character:"
      "  Concept: who they are, in one line. Looks: only what a painter needs, the same every time they are drawn:"
      "  age, build, face and hair, clothes, one thing they carry or a mark that sets them apart."
      $"  Array: the Standard Array ({array}) placed on the six abilities, each number used exactly once."
      "  Start from the class's suggested array below; you may swap two numbers to fit the concept."
      "  Plus2 and Plus1: two different abilities, usually the two the class relies on most."
      "  Skills: exactly the class's number of skills, all from its list, none twice."
      "  Expertise: only for a class that has it, chosen from the character's own skills; otherwise an empty list."
      "The classes:"
      yield! Schema.worldClasses |> List.choose worldClassLine ]
    |> String.concat "\n"

/// The world roller's user turn: the reader's line, or a free choice when the line is empty.
let rollWorldUser (line: string) =
    match line.Trim() with
    | "" -> "The reader left the line empty: choose any world and party you like.\n\nThe new world and party."
    | words -> $"THE READER'S LINE: {words}\n\nThe new world and party for this line."

// ---------- Questions to the DM (#120) ----------

/// The asker: the DM answering a player's question at the table, between pages. It sees only the players' view (never
/// the state slice, the DM's notebook, hidden places or the dice seed), so an answer cannot give a secret away, plus
/// what was told at the table before. The roll decision comes first (#124: with "say the party does not know yet"
/// before it, Gemma answered every hidden thing with "you see nothing" and never offered a check). An answer that sets
/// something new says so in NewFacts; code checks each against the world (Ask.settle) and stores it, so later pages
/// keep to it. No example answers (docs/holly-lessons.md); the skill list classifies.
let asker =
    """You are the Dungeon Master of a D&D storybook game, answering a player's question at the table between turns.
No time passes and nothing happens in the story while you answer.
You see only what the players know: the party's sheet, the people with them, the story so far, the latest page, and
what you have told them at the table before.
First decide whether a roll is needed. Choose NeedsCheck when the answer is hidden or uncertain and a character could
find it out by trying: someone or something that may be hidden, out of sight or out of earshot; whether someone is
lying or what they mean to do; whether something is trapped; what a strange creature, mark or thing is; whether a
climb or another feat is safe. Give the one skill that would settle it (Perception to spot or hear, Investigation to
search, Insight to read a person, Arcana, History, Nature or Religion to recall lore, Survival for tracks and the
wild, Athletics to climb, jump or swim) and say in one sentence that the party would have to try; never give the
result. Never answer such a question by saying the party notices nothing or cannot tell: that gives the result.
No roll tells the future: a question about what will happen is never NeedsCheck. Choose Told, say the party cannot
know yet, and add no new facts.
Otherwise choose Told. Answer from what is written below first. If it is there, use it and add no new facts.
If it is not, you may decide a small, ordinary detail the party could plainly see or already know (how far a place is,
what the weather is like on the road, what a common thing looks like), and write each new detail in NewFacts: a Fact
(a short key and its value), a Lore line, or a Describe for someone or something listed below, then say each one in
your answer in the same words, numbers included: the players must hear every detail you set. NewFacts are only for
details nothing below already gives; never copy the page or the sheet into them. Never decide secrets, hidden things
or how anything will turn out: for the future, or what someone has not said and no roll could find out, say the party
does not know yet, and add no new facts.
Speak as the DM to the players: warm, plain and short, at most three sentences, in the second person ("you")."""

/// A table answer as the page shows it, at most.
let maxAnswer = 400

/// The latest answers given at the table that the asker sees.
let tableHistory = 6

/// The asker's user turn, from players-safe parts only (as `suggestUser`): the players' sheet, the people with the
/// party as the party saw them, the journal's summaries, the latest page's words, what was told at the table before
/// (earlier questions and answers, and the facts and lore they set), what an answer may describe (id: name), then the
/// player's question.
let askUser
    (sheet: string)
    (people: string list)
    (journal: string list)
    (latestPage: string)
    (told: string list)
    (describable: string list)
    (question: string)
    =
    let recent = journal |> List.skip (max 0 (journal.Length - suggestionJournal))

    let section (title: string) (lines: string list) = if lines.IsEmpty then [] else [ ""; title; yield! lines ]

    [ sheet.Trim()
      yield! section "PEOPLE WITH THE PARTY:" people
      yield! section "STORY SO FAR (one line per page):" (recent |> List.map (fun line -> $"- {line.Trim()}"))
      yield! section "THE LATEST PAGE:" (if String.IsNullOrWhiteSpace latestPage then [] else [ latestPage.Trim() ])
      yield! section "TOLD AT THE TABLE BEFORE:" told
      yield! section "YOU MAY DESCRIBE (id: name):" describable
      ""
      $"THE PLAYER ASKS: {question.Trim()}"
      ""
      "Your answer as the DM." ]
    |> String.concat "\n"

/// An answer as the page shows it: spaces collapsed, cut at `maxAnswer` on a word.
let tidyAnswer (answer: string) =
    let single =
        String.Join(" ", answer.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries))

    if single.Length <= maxAnswer then
        single
    else
        let cut = single.Substring(0, maxAnswer)

        match cut.LastIndexOf ' ' with
        | space when space > 0 -> cut.Substring(0, space).TrimEnd(',', ';', ':') + "…"
        | _ -> cut + "…"

// ---------- The DM's notebook (#30, docs/design/dm-notebook.md) ----------
// New prompts, unmeasured until the A/B in the design's eval plan. Their lines are joined with "\n" in code, so the
// text does not depend on the source file's line endings. No example phrasings (docs/holly-lessons.md).

/// The plotter: the DM planning between pages. It writes only words (secrets and their clues, clocks and their steps,
/// the scene's question); code decides what is needed, checks the drafts (Notebook.merge) and moves everything after.
/// It reads the whole state and its own notebook: nothing it writes is shown to the players.
let plotter =
    [ "You are the dungeon master of an illustrated D&D storybook, planning in secret between pages. The players never read what you write here. You are given the state of the world, the story so far and your notebook. Write what you are asked for under WRITE NOW."
      ""
      "A plan sets pressure and direction. It never decides what the party does or how things end."
      ""
      "- A secret is a truth about this world that the players do not know yet and that would change what they do. Truth: one plain sentence. Clues: two or three different ways to learn of it. A clue is one sentence saying what the party would see, hear, find or be told; it points toward the truth and never states it. Where: the place, person or thing in the state that holds the clue (AtPlace, WithPerson or OnThing, by id), or Anywhere with how it reaches the party. Put the clues of one secret in different spots, at least one of them where the party is now or will soon be. Never on a party member."
      "- A clock is someone's plan, or a danger, that moves on by itself while the party does other things. Name: a few words. Owner: the id of the non-player whose plan it is, or nobody for a danger that is no one's plan. Wants: what the owner is after, in one sentence. Steps: three to five things that happen in order if nobody stops them, one sentence each, each leaving signs the party could later come upon; the last step is the outcome the party would want to prevent. Pace: Fast, Steady or Slow."
      "- The scene is what the party is in the middle of right now, in the place where they are: one question about the next few minutes of the story, ending in a question mark. It is not the quest and not the whole adventure: whatever the party does, it has its answer within three or four pages. Endings: two to four different ways it could be settled, a few words each, at least one of them bad for the party."
      ""
      "Use only people, places and things that are in the state, by the ids in [brackets]. Build on what has already happened and never contradict it. Keep to the world's tone and limits. Do not repeat anything already in your notebook." ]
    |> String.concat "\n"

let private siteWords (world: World) (site: ClueSite) =
    match site with
    | AtPlace place ->
        let placeName =
            world.Locations.TryFind place |> Option.map _.Name |> Option.defaultValue (Id.location place)

        $"at {placeName}"
    | WithPerson person -> $"with {name world person}"
    | OnThing thing ->
        let thingName = world.Items.TryFind thing |> Option.map _.Name |> Option.defaultValue (Id.item thing)
        $"on {thingName}"
    | Anywhere how -> if String.IsNullOrWhiteSpace how then "anywhere" else $"anywhere: {how}"

/// The notebook for the plotter, the hidden parts included: what it must build on and not repeat. What is in play is
/// whole (the secrets not yet earned with their clues, the running clocks with their steps); what is finished is one
/// line each, the newest `Notebook.pastShown` only (#164), so the text does not grow with the story.
let notebookText (world: World) =
    let notebook = world.Notebook

    let pastSecret (secret: Secret) =
        match secret.EarnedOn with
        | Some page -> $"- {secret.Truth} (known to the party since page {page})"
        | None -> $"- {secret.Truth}"

    let openSecret (secret: Secret) =
        $"- {secret.Truth} (not yet known)"
        :: [ for clue in secret.Clues ->
                 let found =
                     match clue.FoundOn with
                     | Some page -> $", found on page {page}"
                     | None -> ""

                 $"  clue: {clue.Text} ({siteWords world clue.Site}{found})" ]

    let owner (clock: ProgressClock) =
        clock.Owner |> Option.map (fun owner -> $", {name world owner}'s") |> Option.defaultValue ""

    let pastClock (clock: ProgressClock) =
        match clock.Stopped, List.tryLast clock.Steps with
        | false, Some outcome -> $"- {clock.Name}{owner clock} (done: {outcome})"
        | _ -> $"- {clock.Name}{owner clock} (stopped)"

    let runningClock (clock: ProgressClock) =
        $"- {clock.Name}{owner clock} ({clock.Filled} of {clock.Steps.Length} steps done)"
        :: [ for index, step in List.indexed clock.Steps ->
                 let mark = if index < clock.Filled then "done" else "to come"
                 $"  {index + 1}. {step} ({mark})" ]

    let section title (lines: string list) = if lines.IsEmpty then [] else title :: lines

    let lines =
        [ yield!
              section
                  "SECRETS:"
                  ((Notebook.pastSecrets notebook |> List.map pastSecret)
                   @ (Notebook.openSecrets notebook |> List.collect openSecret))
          yield!
              section
                  "CLOCKS:"
                  ((Notebook.pastClocks notebook |> List.map pastClock)
                   @ (Notebook.runningClocks notebook |> List.collect (snd >> runningClock)))
          yield!
              section
                  "WHAT PEOPLE WANT:"
                  [ for KeyValue(who, wants) in notebook.Agendas -> $"- {name world who}: {wants}" ]
          match notebook.Scene with
          | Some scene ->
              let endings =
                  if scene.Endings.IsEmpty then "" else " It can end: " + String.concat "; " scene.Endings + "."

              yield $"SCENE: {scene.Question}{endings}"
          | None -> () ]

    if lines.IsEmpty then "(empty)" else String.concat "\n" lines

/// The plotter's user turn after the last of `pages`: the state slice (the DM's view), the notebook, then what code
/// wants written. `lastScene`: the question just answered, when the scene is being replaced.
let plotUser (world: World) (pages: Page list) (wanted: Notebook.Needs) (lastScene: string option) =
    let over =
        match lastScene with
        | Some question -> $" The last scene is over; its question was: {question}"
        | None -> ""

    let asks =
        [ if wanted.Secret || wanted.Clock then
              if wanted.Secret then
                  "- Secrets: one or two new secrets."
              else
                  "- Secrets: none now (an empty list)."

              if wanted.Clock then "- Clocks: one new clock." else "- Clocks: none now (an empty list)."
          $"- Scene: the scene the party is in now.{over}" ]

    String.concat
        "\n"
        [ yield (stateSlice world pages).TrimEnd()
          yield ""
          yield "YOUR NOTEBOOK:"
          yield notebookText world
          yield ""
          yield "WRITE NOW:"
          yield! asks ]

/// One side question of the plot step, read from odds like the quest check: the fact asked about, the player's words
/// and the beat of the page just written, then YES or NO in `order`.
let private pageQuestion
    (fact: string)
    (input: string)
    (beat: string)
    (question: string)
    (yes: string)
    (no: string)
    (order: string list)
    =
    let options = Map [ "YES", yes; "NO", no ]
    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.concat
        "\n"
        [ yield fact
          yield $"The player wrote: {input}"
          yield $"What happened: {beat}"
          yield question
          yield! lines
          yield $"Answer with one word: {words}." ]

/// The scene check: is the scene's question settled by the page? Asked after each turn page while a scene is open.
/// Three rewordings were tried on 12 Dec and all lost to this one on 71 real scene pages
/// (spikes/phase6/notebook_scene_odds_20261212.txt): this wording accepts 6 of 10 finished scenes and 0 of 44
/// unfinished ones; "Is this scene over now?" with the endings shown, 1 of 10 (the model waits for the action to
/// stop); this wording with the endings shown, 3 of 10 (it looks for a listed ending); without "plainly", 2 of 8
/// unfinished tuning pages. So the scene's endings are not shown here. The scenes that never ended had story-sized
/// questions: that is the plotter's line to fix, not this one.
let sceneRule =
    "You help run a D&D storybook game. A scene's question is answered only when the story plainly settles it, one way or the other; progress, plans and hints are not an answer."

let sceneQuestion (scene: Scene) (input: string) (beat: string) (order: string list) =
    pageQuestion
        $"Scene question: {scene.Question}"
        input
        beat
        "Is the scene's question answered now?"
        "what happened plainly settles the question"
        "the question is still open"
        order

/// The stale check (#201): does a scene question that the plotter has just drafted ask about something the page
/// already settled? In r3-dev-nb the plotter asked "Can Hilde catch Pip's boot before he tumbles?" after the page on
/// which he fell; the Resolver then played the fall again and charged it twice. Asked once for each drafted scene,
/// about the page it was drafted after; a YES in both orders drops the draft (Pipeline.plotStep). The draft's
/// endings are not shown (the scene check's lesson, above). It is a narrow check. On 130 drafts labelled by two
/// fresh readers (spikes/phase6/notebook_stale_scene_20261215.txt) it drops 1 of 4 stale and 0 of 62 open drafts in
/// the tune half (the 1 is Pip's fall, at 0.99 and 0.98), and 0 of 3 stale and 1 of 61 open in the confirm half. The
/// scene check's own words, asked about the draft, drop 17 of 62 open drafts; "Has the event that this question
/// waits for already happened?" drops no stale draft at the threshold. The word-for-word redraft, the commoner
/// fault, is refused by code (Notebook.merge).
let staleRule =
    "You help run a D&D storybook game. After each page a new scene question is written. It must ask about what comes next. It is stale when the page has already settled it: what it asks about has plainly happened, or has plainly failed for good."

let staleQuestion (scene: Scene) (input: string) (beat: string) (order: string list) =
    pageQuestion
        $"New scene question: {scene.Question}"
        input
        beat
        "Has the page already settled this question?"
        "what happened already decides it"
        "it is still open after this page"
        order

/// The clue check: did the page give the party this clue? Asked only about clues that were on offer on the page.
let clueRule =
    "You help run a D&D storybook game. The party has a clue only when the story plainly shows them seeing, hearing, finding or being told it; a chance to find it is not enough."

let clueQuestion (clue: Clue) (input: string) (beat: string) (order: string list) =
    pageQuestion
        $"Clue: {clue.Text}"
        input
        beat
        "Did the party get this clue?"
        "what happened plainly gives the party this clue"
        "the party does not have it yet"
        order

/// The hinder check: did the party set a running clock's plan back? Asked about each running clock.
let hinderRule =
    "You help run a D&D storybook game. A plan is set back only when what the party did plainly makes it harder or slower to carry out; talk, suspicion and intentions are not enough."

let hinderQuestion (clock: ProgressClock) (input: string) (beat: string) (order: string list) =
    let next = clock.Steps |> List.tryItem clock.Filled |> Option.defaultValue ""

    pageQuestion
        $"Plan: {clock.Name}. Its next step: {next}"
        input
        beat
        "Did the party set this plan back?"
        "what the party did plainly hinders the plan"
        "the plan goes on as before"
        order

/// The cast question (#183, docs/design/picture-cast.md): is this person in the page's picture? Asked after the page,
/// once for each person present outside the standing party, in both option orders.
let castRule =
    "You help illustrate a D&D storybook. You read the illustrator's shot for one picture and say whether one person is in it."

/// `look` is the person's whole text (Illustrate.looks).
let castQuestion (name: string) (look: string) (shot: string) (order: string list) =
    let options = Map [ "YES", $"the shot shows {name}"; "NO", $"the shot leaves {name} out" ]

    String.concat
        "\n"
        [ yield $"The shot: {shot}"
          yield $"The person: {name}. {look}"
          yield
              $"Is {name} in this picture? They are in it when the shot shows them by name, by role or by description, even small or in the background. They are not in it when the shot leaves them out, or shows only their eyes, a hand or a thing of theirs."
          yield! optionLines options order
          yield oneWord order ]

/// The cast tiebreak (#183, docs/design/picture-cast.md section 6): asked only about a person the cast question and
/// the shot's names disagree on, with everyone else present listed, so a figure the shot describes can be matched to
/// the right one of them.
let castTiebreakRule =
    "You help illustrate a D&D storybook. You read the illustrator's shot for one picture and say whether it shows one particular person, not someone else who is there."

/// `look` and each of `others`' looks are their whole text (Illustrate.looks).
let castTiebreakQuestion
    (name: string)
    (look: string)
    (others: (string * string) list)
    (shot: string)
    (order: string list)
    =
    let options =
        Map
            [ "YES", $"the shot shows {name}"
              "NO", $"the shot shows someone else there, or nobody, in their place" ]

    String.concat
        "\n"
        [ yield $"The shot: {shot}"
          yield $"The person: {name}. {look}"
          match others with
          | [] -> yield "Nobody else is here."
          | _ ->
              yield "Also here:"
              yield! others |> List.map (fun (other, otherLook) -> $"- {other}. {otherLook}")
          yield
              $"Is {name} in this picture? Answer YES only when the shot shows {name}, by name, by role or by description, even small, in shadow or in the background, and the figure it shows fits {name} better than anyone else here. Answer NO when the figure fits someone else here better, or the shot shows only a place, a shadow, eyes, a hand or a thing of theirs."
          yield! optionLines options order
          yield oneWord order ]

/// The Resolver's note from the DM's notebook, appended after its request on a turn page (never in a fight, never in
/// the state slice, which the Interpreter and Narrator also read). `world` and `pages`: before the page being written.
/// Code decides every line: the scene and whether it has run long, the clues on offer (Notebook.cluesOnOffer: one for
/// each open secret, its site present, none on the page after a find), the truths
/// already earned (an unearned truth is in no prompt but the plotter's, so the Resolver cannot tell it), what the
/// people present want, and what the step after the last page left pending. Empty with an empty notebook: the request
/// is then byte-identical.
let notebookNote (world: World) (pages: Page list) =
    let notebook = world.Notebook
    let number = pages.Length

    if world.Combat.IsSome || Notebook.isEmpty notebook then
        ""
    else
        let sceneLines =
            match notebook.Scene with
            | None -> []
            | Some scene ->
                let endings =
                    if scene.Endings.IsEmpty then "" else " It can end: " + String.concat "; " scene.Endings + "."

                let age = Notebook.sceneAge pages scene

                [ yield $"SCENE QUESTION: {scene.Question}{endings}"
                  if age >= Notebook.sceneLong then
                      yield
                          $"This scene has run {age} pages. Let this page bring it to one of its endings, or change the situation so that it must end soon." ]

        let pending =
            notebook.Pending
            |> List.map (fun note ->
                match note with
                | SceneOver question ->
                    $"THE LAST SCENE IS OVER ({question}) If the player's action allows, move on: let time pass or the party travel, and do not go back over it."
                | Meanwhile step ->
                    $"MEANWHILE, away from the party: {step} The party meets only its signs, and only where they could."
                | Complication(Some step) ->
                    $"COMPLICATION: the scene has stalled. This happens now, in front of the party, whatever they are doing: {step}"
                | Complication None ->
                    "COMPLICATION: the scene has stalled. Something happens now that the party must answer: a new danger, an arrival or a turn for the worse that bears on the scene question.")

        let clues =
            match Notebook.cluesOnOffer world number with
            | [] -> []
            | offered ->
                "CLUES THE PARTY CAN FIND HERE (give one only when the action earns it: a search, a question, a success; on a failed roll a clue can still come, at a cost. When you give one, say plainly in the beat what the party learns):"
                :: [ for _, clue in offered -> $"- {clue.Text} ({siteWords world clue.Site})" ]

        let earned =
            match Notebook.recentlyEarned number notebook with
            | [] -> []
            | truths ->
                "THE PARTY HAS EARNED THIS (it may come out plainly now, when the action fits; record it with AddLore):"
                :: [ for truth in truths -> $"- {truth}" ]

        let wants =
            match Notebook.agendasHere world with
            | [] -> []
            | agendas ->
                "WHAT THEY WANT:"
                :: [ for character, wanted in agendas -> $"- {character.Name} [{Id.character character.Id}]: {wanted}" ]

        match sceneLines @ pending @ clues @ earned @ wants with
        | [] -> ""
        | lines ->
            "\n\nDM NOTES (your own plan, hidden from the players: use it to decide what happens, never quote it):\n"
            + String.concat "\n" lines

/// "a", "a or b", "a, b or c".
let private anyOf (words: string list) =
    match List.rev words with
    | [] -> ""
    | [ only ] -> only
    | last :: rest -> String.concat ", " (List.rev rest) + " or " + last

/// What one kind of cost is, and the ops that record it (the fail-forward note's middle). Each is a definition and its
/// ops, with no sample outcomes: an example in a rule becomes a stock phrase (docs/holly-lessons.md).
/// - A step cost gives the step's own words from the notebook (`step`, Notebook.costStep): the plotter wrote them
///   for this story, so they cannot restate the failure. Round 4: the step also has a price, and code names its
///   kind. In round 3 half of the step pages were omens (a sound, a light, weather) that took nothing. The price
///   is a worse position for whoever failed, as on a position page. The first wording named the place; the smoke
///   run recorded that as a tag that describes the step on about half of its pages, so it was revised once
///   (docs/design/dm-notebook.md, "Round 4"). A step cost always has its step (Notebook.failCost).
/// - Position is round 2's, word for word, when `worn` is empty. `worn` (Notebook.costConditions) are the
///   conditions that the last cost pages gave: naming what was repeated stops the repeat (holly-lessons). The
///   step note names them too.
/// - Gear names the things it may take (`things`, from Notebook.costItems, each with its id) and asks for a drop
///   or a mark, never a loss for good: Rulings.costLimits refuses a DestroyItem on such a page. With nothing to
///   name (never from Notebook.failCost) the cost is position.
let failCostWords (step: string option) (things: string list) (worn: Condition list) (cost: FailCost) =
    let another =
        match worn |> List.map (fun condition -> $"{condition}") with
        | [] -> ""
        | [ only ] -> $" Choose a condition other than {only}, which an earlier failure gave."
        | several -> $" Choose a condition other than {anyOf several}, which earlier failures gave."

    let position =
        $"POSITION. Whoever failed ends up in a worse position than before. Record it with AddCondition on them, or with SetFact when no condition fits.{another} This failure does not bring a new enemy."

    match cost, step, things with
    | (ClockStep _ | PendingStep), Some step, _ ->
        // The plotter's steps are lines, not always sentences: end it, so that the rule after it reads apart.
        let ended = if step.EndsWith '.' || step.EndsWith '!' || step.EndsWith '?' then step else step + "."

        $"SOMETHING ELSE MOVES. While the party fails, this happens: {ended} It happens on this page, in front of the party, and it catches whoever failed, who ends up in a worse position because of it. Record that with AddCondition on them, and record the step itself with SetFact when no other op holds it.{another} Add no enemy that it does not name."
    | LostGear, _, _ :: _ ->
        $"GEAR. The party drops or damages one thing that it carries, and the thing is {anyOf things}. It is not destroyed. A dropped thing is recorded with TransferItem to here, where it lies until someone picks it up. A damaged thing is recorded with SetTag on the item. This failure does not bring a new enemy."
    | LostGear, _, []
    | WorsePosition, _, _
    | ClockStep _, None, _
    | PendingStep, None, _ -> position

/// The fit question (#30 round 5; Ryan's idea of 13 Dec, in the roll check's framing): is the character in the
/// condition that a failed roll's cost gave them? It sees only the page's beat (the Resolver's own account of what
/// happened: the cost line) and the SRD's text of the condition (Srd.conditionRule); no state and no story. Both
/// option orders; the condition is kept only on a YES in both (Rulings.fitKept). On 207 conditions of round 4's cost
/// pages, labelled by two fresh readers and frozen first, this wording (the first written, the only one tried) keeps
/// 21 of 26 fitting conditions and refuses 62 of 73 unfit ones in the confirm half; 26 of 30 and 72 of 78 in the tune
/// half (spikes/phase6/cost_condition_fit_20261215.txt). Only 27% of the set's conditions fit.
let fitRule (condition: Condition) =
    $"You help run a D&D 5e storybook game. A character gets a condition only when what happened to them puts them in it. The {condition} condition, by the rules: {Srd.conditionRule condition}"

let fitQuestion (name: string) (condition: Condition) (beat: string) (order: string list) =
    let options =
        Map
            [ "YES", $"what happened leaves {name} {condition}"
              "NO", $"what happened does not leave {name} {condition}" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.concat
        "\n"
        [ yield $"What happened: {beat}"
          yield $"After this, is {name} {condition}?"
          yield! lines
          yield $"Answer with one word: {words}." ]

/// The fail-forward note (#30), appended after the Resolver's request on a turn page where a party member failed a
/// check or lost a contest. A short per-request note naming the drift (holly-lessons): on the passive set 68% of such
/// pages changed nothing (docs/evals.md "Failed rolls"). Code names the kind of cost (`cost`, from Notebook.failCost
/// over `world`, the state before the page, the story's `pages` and the page's `rolls`), so that the costs are
/// spread, and what the note may name: the step, the things, the worn conditions. Empty with no cost.
let failNote (world: World) (pages: Page list) (rolls: RollResult list) (cost: FailCost option) =
    match cost with
    | Some cost ->
        let step = Notebook.costStep world.Notebook cost

        let things =
            Notebook.costItems world pages rolls
            |> List.map (fun item ->
                let owner =
                    match item.Holder with
                    | HeldBy who ->
                        world.Characters.TryFind who |> Option.map (fun character -> $"{character.Name}'s ")
                    | InLocation _
                    | InContainer _ -> None

                $"""{owner |> Option.defaultValue ""}{item.Name} [{Id.item item.Id}]""")

        let worn = Notebook.costConditions world pages

        $"\n\nA ROLL FAILED. The failure stands, and it costs the party this: {failCostWords step things worn cost} Do not leave things as they were, and do not close the way forward."
    | None -> ""
