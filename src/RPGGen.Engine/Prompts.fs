/// What the models see. Every prompt starts with the same stable prefix (world bible and state slice), so
/// LM Studio can reuse its prompt cache across the Interpreter, Resolver and Narrator calls of a page.
module RPGGen.Engine.Prompts

open System
open System.Text
open RPGGen.Core

let private clock (GameTime m) =
    let day = m / 1440 + 1
    let h = (m % 1440) / 60
    let mm = m % 60
    $"day {day}, {h:D2}:{mm:D2}"

let private gold cp =
    let gp, sp, c = cp / 100, (cp % 100) / 10, cp % 10
    [ if gp > 0 then $"{gp} gp"
      if sp > 0 then $"{sp} sp"
      if c > 0 then $"{c} cp" ]
    |> function
        | [] -> "no coin"
        | xs -> String.Join(" ", xs)

let private conditions (c: Character) =
    [ match c.Life with
      | Down -> "DOWN at 0 HP"
      | Dead -> "DEAD"
      | Alive -> ()
      for KeyValue(k, _) in c.Conditions do
          string k
      if c.Exhaustion > 0 then $"Exhaustion {c.Exhaustion}" ]
    |> function
        | [] -> "none"
        | xs -> String.Join(", ", xs)

let private live (i: Item) = not (i.Tags.Contains "destroyed")

let private itemLine (w: World) (owner: Character option) (i: Item) =
    let equipped = owner |> Option.exists (fun c -> c.Equipped.Contains i.Id)
    let qty = if i.Quantity > 1 then $" x{i.Quantity}" else ""

    let kind =
        match i.Kind with
        | Weapon k -> $" (weapon: {k})"
        | Armor k -> $" (armour: {k})"
        | Treasure v -> $" (worth {gold v})"
        | Gear -> ""

    let inside =
        w.Items.Values
        |> Seq.filter (fun x -> live x && x.Holder = InContainer i.Id)
        |> Seq.map (fun x -> $"{x.Name} [{Id.item x.Id}]")
        |> Seq.toList

    let contents = if inside.IsEmpty then "" else $"""; contains {String.Join(", ", inside)}"""
    let tags = if i.Tags.IsEmpty then "" else $""" <{String.Join(", ", i.Tags)}>"""
    $"""{i.Name} [{Id.item i.Id}]{qty}{kind}{(if equipped then " equipped" else "")}{tags}{contents}"""

let private tags (t: Set<string>) =
    if t.IsEmpty then "" else $""" <{String.Join(", ", t)}>"""

let private sheet (w: World) (c: Character) =
    let cls =
        c.Class |> Option.bind Srd.tryClass |> Option.map (fun k -> $"{k.Name} {c.Level}") |> Option.defaultValue "NPC"

    let a = c.Abilities
    let held = World.itemsHeldBy c.Id w |> List.filter live |> List.map (itemLine w (Some c))

    let skills =
        c.SkillProficiencies
        |> Seq.map (fun s -> $"{s} +{Sheet.skillBonus c s}")
        |> fun xs -> String.Join(", ", xs)

    $"""- {c.Name} [{Id.character c.Id}]: {c.Concept}; {cls}; HP {c.Hp.Current}/{c.Hp.Max}; AC {c.ArmorClass}; conditions: {conditions c}{tags c.Tags}
  Str {a.Str} Dex {a.Dex} Con {a.Con} Int {a.Int} Wis {a.Wis} Cha {a.Cha}; skilled: {skills}; {gold c.Gold}
  Looks: {c.Visual}. Now: {c.Description}
  Carrying: {(if held.IsEmpty then "nothing" else String.Join("; ", held))}"""

let private npcLine (w: World) (c: Character) =
    let held = World.itemsHeldBy c.Id w |> List.filter live |> List.map (fun i -> i.Name)
    let carrying = if held.IsEmpty then "" else $"""; carrying {String.Join(", ", held)}"""

    $"- {c.Name} [{Id.character c.Id}]: {c.Concept}; {c.Attitude}; HP {c.Hp.Current}/{c.Hp.Max}; AC {c.ArmorClass}; conditions: {conditions c}{tags c.Tags}{carrying}. {c.Description}"

/// The state slice: everything the models may rely on, with ids in [brackets].
let stateSlice (w: World) (summaries: string list) =
    let sb = StringBuilder()
    let line (s: string) = sb.AppendLine s |> ignore
    let b = w.Bible
    line $"WORLD: {b.Title}. Genre: {b.Genre}. Tone: {b.Tone}. Magic: {b.Magic}. Never: {b.Limits}."
    line $"TIME: {clock w.Clock}. WEATHER: {w.Weather}."
    line ""
    let here = w.Locations[w.PartyLocation]
    line "PARTY:"

    for id in w.Party do
        line (sheet w w.Characters[id])

    line ""
    line $"HERE: {here.Name} [{Id.location here.Id}]{tags here.Tags}. {here.Description}"

    for e in here.Exits do
        let dest = w.Locations.TryFind e.To |> Option.map _.Name |> Option.defaultValue "?"
        line $"  Exit: {e.Label} -> {dest} [{Id.location e.To}]{tags e.Tags}"

    let others =
        World.present w |> List.filter (fun c -> c.Kind = NonPlayer)

    if not others.IsEmpty then
        line "  People and creatures here:"

        for c in others do
            line ("  " + npcLine w c)

    let loose = World.itemsAt here.Id w |> List.filter live

    if not loose.IsEmpty then
        line "  Things here:"

        for i in loose do
            line $"  - {itemLine w None i}"

    let elsewhere = w.Locations.Values |> Seq.filter (fun l -> l.Id <> here.Id) |> Seq.toList

    if not elsewhere.IsEmpty then
        line ""
        line "OTHER KNOWN PLACES:"

        for l in elsewhere do
            let people =
                w.Characters.Values
                |> Seq.filter (fun c -> c.Location = l.Id && c.Kind = NonPlayer)
                |> Seq.map (fun c -> $"{c.Name} [{Id.character c.Id}]")
                |> Seq.toList

            let who = if people.IsEmpty then "" else $"""; people: {String.Join(", ", people)}"""
            line $"- {l.Name} [{Id.location l.Id}]{tags l.Tags}: {l.Description}{who}"

    if not w.Quests.IsEmpty then
        line ""
        line "QUESTS:"

        for q in w.Quests.Values do
            let status =
                match q.Status with
                | Active -> "active"
                | Completed o -> $"completed ({o})"
                | Failed o -> $"failed ({o})"

            let notes = if q.Notes.IsEmpty then "" else $""" Notes: {String.Join(" ", q.Notes)}"""
            line $"- {q.Title} [{Id.quest q.Id}], {status}: {q.Goal}.{notes}"

    if not w.Facts.IsEmpty then
        line ""
        line "FACTS:"

        for KeyValue(k, v) in w.Facts do
            line $"- {k} = {v}"

    if not w.Lore.IsEmpty then
        line ""
        line "LORE:"

        for l in w.Lore do
            line $"- {l}"

    if not summaries.IsEmpty then
        line ""
        line "STORY SO FAR (one line per page):"

        for i, s in List.indexed summaries do
            line $"{i}. {s}"

    sb.ToString()

let private name (w: World) id =
    w.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let private d20 (r: D20) =
    let faces =
        match r.Faces with
        | [ one ] -> string one
        | many -> $"""{String.Join(" and ", many)} ({r.Advantage}, kept {r.Kept})"""

    let m = if r.Modifier >= 0 then $"+ {r.Modifier}" else $"- {-r.Modifier}"
    $"rolled {faces} {m} = {r.Total}"

/// The dice results, plainly, for the Resolver.
let rolls (w: World) (results: RollResult list) =
    [ for r in results do
          match r with
          | Checked(who, kind, dc, roll, ok) ->
              let what =
                  match kind with
                  | SkillCheck s -> $"{s} check"
                  | AbilityCheck a -> $"{a} check"
                  | SavingThrow a -> $"{a} saving throw"

              $"""- {name w who}: {what} against DC {dc}: {d20 roll}: {(if ok then "SUCCESS" else "FAILURE")}"""
          | Contested(who, a, opp, b, wins) ->
              $"- {name w who} {d20 a} against {name w opp} {d20 b}: {(if wins then name w who else name w opp)} WINS"
          | Attacked(who, target, weapon, roll, ac, hit, crit, dmg) ->
              let outcome =
                  if crit then $"CRITICAL HIT for {dmg} damage"
                  elif hit then $"HIT for {dmg} damage"
                  else "MISS"

              $"- {name w who} attacks {name w target} with {weapon}: {d20 roll} against AC {ac}: {outcome}"
          | Unrolled who -> $"- {name w who}: no roll needed"
          | Refused(who, why) -> $"- {name w who}: cannot do this ({why})" ]
    |> fun xs -> String.Join("\n", xs)

/// Events rendered as plain facts (for the Resolver after mechanics, and for the Narrator).
let facts (before: World) (after: World) (events: Event list) =
    let n id = name after id
    let loc id = after.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)
    let itm id = after.Items.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.item id)

    let holder =
        function
        | InLocation l -> $"left at {loc l}"
        | HeldBy c -> $"now with {n c}"
        | InContainer i -> $"put inside {itm i}"

    [ for e in events do
          match e with
          | CharacterCreated c -> $"{c.Name} appears: {c.Description}"
          | ItemCreated i -> $"there is {i.Name}: {i.Description}"
          | LocationCreated l -> $"a place: {l.Name}, {l.Description}"
          | ExitAdded(from, x) -> $"from {loc from}, {x.Label} leads to {loc x.To}"
          | CharacterMoved(c, l) -> $"{n c} goes to {loc l}"
          | PartyMoved(l, _) -> $"the party goes to {loc l}"
          | ItemTransferred(i, h) -> $"{itm i}: {holder h}"
          | ItemDestroyed(i, why) -> $"{itm i} is destroyed ({why})"
          | Damaged(c, amount, t, why, hp) ->
              let state = if hp.Current = 0 then "and falls" elif hp.Current * 2 < hp.Max then "and is badly hurt" else "and is hurt"
              $"{n c} takes {t} damage from {why} {state}"
          | Healed(c, _, _) -> $"{n c} recovers some strength"
          | LifeChanged(c, Down) -> $"{n c} is down, unconscious"
          | LifeChanged(c, Dead) -> $"{n c} dies"
          | LifeChanged(c, Alive) -> $"{n c} is conscious again"
          | ConditionAdded(c, k, _) -> $"{n c} is now {k}"
          | ConditionRemoved(c, k) -> $"{n c} is no longer {k}"
          | ExhaustionSet(c, lvl) -> $"{n c} is exhausted (level {lvl})"
          | AttitudeChanged(c, a) -> $"{n c} is now {a} toward the party"
          | FactSet(k, v) -> $"{k}: {v}"
          | LoreAdded t -> t
          | QuestStarted q -> $"a new purpose: {q.Title} ({q.Goal})"
          | QuestNoted(q, note) -> note
          | QuestEnded(q, Completed o) -> $"{after.Quests[q].Title} is done: {o}"
          | QuestEnded(q, Failed o) -> $"{after.Quests[q].Title} has failed: {o}"
          | TimeAdvanced m when m >= 60 -> $"{m / 60} hours pass"
          | WeatherSet weather -> $"the weather turns: {weather}"
          | LevelGained(c, l, _) -> $"{n c} grows stronger (level {l})"
          | Equipped(c, i) -> $"{n c} readies {itm i}"
          | GoldChanged(c, cp) when cp > 0 -> $"{n c} gains {gold cp}"
          | GoldChanged(c, cp) -> $"{n c} pays {gold -cp}"
          | DescriptionUpdated(_, t) -> t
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
ops that make the beat true. Every change that matters later must be an op; the narrator may not invent any.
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
  bandit-captain, or null). Names are display names as people would say them, never slugs.
- CreateLocation when the party reaches a place that is not yet in the state, even one mentioned in a
  description: ConnectTo "here"; WayThere says how one goes from here to the new place, WayBack how one
  returns; PartyEntersNow true if the whole party goes there now.
- MoveParty to travel to a known place. The party never splits: if only some of them get somewhere (one
  climbs ahead), the party has not moved yet; say so in the beat. MoveCharacter is for NPCs only.
- TransferItem when an existing thing changes hands: its Destination is the receiver's id.
- CreateItem: Category Gear, Weapon or Armor (with its SRD key, e.g. longsword, dagger, shortbow,
  leather-armor, chain-mail, shield) or Treasure (with ValueCp).
- Damage is only for hazards (falls, traps, fire, poison), never for attacks, and only if the beat says
  someone is hurt. Nuisance for a scrape or a sting, Deadly for a real catastrophe.
- Heal only for healing magic or potions. Never for rests (the code already did that).
- AddCondition with SRD conditions (Prone, Poisoned, Frightened, Restrained, ...) and minutes, or null.
- UpdateDescription only for a lasting change to a person or thing. Never to retell the scene. Places keep
  their descriptions: mark lasting changes to a place with SetTag.
- AwardXp only for a real achievement: Low (a clever solution), Moderate (a hard-won success), High (a quest
  completed or a dangerous foe overcome).
- AdvanceTime when real time passes (searching a room 10, a long walk 60 or more).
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

let interpretUser (slice: string) (input: string) =
    $"{slice}\nTHE PLAYER WRITES:\n{input}"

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
    let opts =
        [ "ROLL", "the outcome is uncertain and failing would matter"
          "NO", "it is ordinary and unopposed; it simply happens" ]

    let order = if rollFirst then opts else List.rev opts
    let lines = order |> List.map (fun (k, v) -> $"{k}: {v}") |> fun xs -> String.Join("\n", xs)
    let words = order |> List.map fst |> fun xs -> String.Join(" or ", xs)
    $"Does this action need a dice roll?\nAction: {action}\n{lines}\nAnswer with one word: {words}."

/// The rest check (8 Dec): does the party rest, and how long? Only the player's words. Asked in three option
/// orders (each answer moves); odds from logprobs. Wording must match spikes/phase1/rest_odds.py.
let restRule =
    "You help run a D&D 5e storybook game. A short rest is about an hour of sitting, eating or tending wounds. A long rest is a night's sleep, about eight hours. Talking about sleep, planning to rest later, or waiting for something is not a rest."

let restOrders = [ [ "LONG"; "SHORT"; "NO" ]; [ "NO"; "SHORT"; "LONG" ]; [ "SHORT"; "NO"; "LONG" ] ]

let restQuestion (input: string) (order: string list) =
    let opts =
        Map
            [ "LONG", "the party sleeps for the night (a long rest) in this action"
              "SHORT", "the party rests for about an hour (a short rest) in this action"
              "NO", "nobody rests in this action" ]

    let lines = order |> List.map (fun k -> $"{k}: {opts[k]}") |> fun xs -> String.Join("\n", xs)
    let words = String.Join(", ", order)
    $"Does the party rest in this action?\nAction: {input}\n{lines}\nAnswer with one word: {words}."

/// The owner question (8 Dec, spikes/phase1/owner_odds.py), asked only when code finds another character named
/// before the his/her/their/its in front of a copied object (Objects.otherOwnerNamed). Two orders.
let ownerRule =
    "You help run a D&D storybook game. You read the player's sentence and say whose thing it names."

let ownerOrders = [ [ "OWN"; "OTHER" ]; [ "OTHER"; "OWN" ] ]

let ownerQuestion (actor: string) (thing: string) (input: string) (order: string list) =
    let opts = Map [ "OWN", $"it is {actor}'s own"; "OTHER", "it belongs to someone else" ]
    let lines = order |> List.map (fun k -> $"{k}: {opts[k]}") |> fun xs -> String.Join("\n", xs)
    let words = String.Join(", ", order)
    $"Sentence: {input}\nWhose is the {thing} in this sentence?\n{lines}\nAnswer with one word: {words}."

let objectsUser (w: World) (input: string) (actions: PlannedAction list) =
    let actors =
        actions |> List.map (fun a -> $"- {Id.character a.Actor} ({name w a.Actor}): {a.Intent}") |> fun xs -> String.Join("\n", xs)

    $"THE PLAYER WRITES:\n{input}\nACTORS:\n{actors}"

let resolveUser (slice: string) (input: string) (actions: PlannedAction list) (rollText: string) (mechanicsFacts: string list) =
    let acts =
        actions |> List.map (fun a -> $"- {a.Intent}") |> fun xs -> String.Join("\n", xs)

    let applied =
        if mechanicsFacts.IsEmpty then "" else "\nALREADY APPLIED BY THE CODE:\n" + String.Join("\n", mechanicsFacts |> List.map (fun f -> "- " + f))

    $"{slice}\nTHE PLAYER WROTE:\n{input}\n\nACTIONS:\n{acts}\n\nDICE:\n{rollText}{applied}"

let repairUser (original: string) (rejections: Rejection list) =
    let lines =
        rejections
        |> List.map (fun r -> $"""- {Json.serialize r.Op}: {String.Join("; ", r.Errors)}""")
        |> fun xs -> String.Join("\n", xs)

    $"{original}\n\nYOUR PREVIOUS ANSWER HAD OPS THE RULES REJECTED:\n{lines}\nWrite the whole answer again with those ops fixed or left out. Keep everything else that was right."

let private words (s: string) =
    Text.RegularExpressions.Regex.Matches(s.ToLowerInvariant(), @"[a-z']+") |> Seq.map _.Value |> Seq.toArray

let private stopwords =
    set [ "the"; "a"; "an"; "and"; "of"; "to"; "in"; "on"; "at"; "her"; "his"; "their"; "it"; "as"; "with"; "was"; "is"; "for"; "from"; "into"; "that"; "they"; "she"; "he"; "by" ]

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
            |> Array.filter (fun g -> g |> Array.exists (fun x -> not (stopwords.Contains x)))
            |> Array.map (String.concat " ")
            |> Array.distinct
            |> Array.toList)
        |> List.countBy id
        |> List.filter (fun (_, n) -> n >= 2)
        |> List.sortByDescending snd
        |> List.map fst

    let openings =
        recent
        |> List.collect (fun text ->
            Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+")
            |> Array.map words
            |> Array.filter (fun w -> w.Length >= 3)
            |> Array.map (fun w -> String.concat " " w[..2])
            |> Array.toList)
        |> List.countBy id
        |> List.filter (fun (_, n) -> n >= 2)
        |> List.map fst

    (openings @ fourGrams) |> List.distinct |> List.truncate 12

let narrateUser (slice: string) (input: string) (beat: string) (facts: string list) (worn: string list) =
    let f = String.Join("\n", facts |> List.map (fun x -> "- " + x))

    let note =
        if worn.IsEmpty then ""
        else
            let list = String.Join("; ", worn |> List.map (fun w -> $"\"{w}\""))
            $"\n\nWorn phrases from recent pages: {list}. Don't say them again, nor the same thing in other words."

    $"{slice}\nTHE PLAYER WROTE:\n{input}\n\nWHAT HAPPENS (the beat):\n{beat}\n\nFACTS:\n{f}\n\nTell it.{note}"

let openingUser (slice: string) =
    $"{slice}\nThis is the first page. Open the story: set the scene at the party's location and introduce each member of the party by name and look, then leave them on the edge of adventure."
