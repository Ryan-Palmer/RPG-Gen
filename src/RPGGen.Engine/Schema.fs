/// JSON Schemas for model output, generated from the F# types so they cannot drift from the unions.
/// The shape matches Json.options (external tags, named fields, unwrapped records and fieldless tags).
/// Ids become enums of the ids that exist this turn; a union case that needs an id kind with no ids
/// (UpdateQuest when there are no quests) is left out, because an empty enum can match nothing. A case marked
/// `[<ModelHidden>]` (stored, played by code) is never in a schema, and a call can hide more cases of its own.
module RPGGen.Engine.Schema

open System
open System.Collections.Generic
open System.Text.Json.Nodes
open Microsoft.FSharp.Reflection
open FsToolkit.ErrorHandling
open RPGGen.Core

/// The ids the model may refer to this turn. The role lists (docs/combat-rounds.md §5) are for a fight's types only;
/// outside a fight they are empty, and no exploration type uses them.
type Ids =
    {
        Characters: string list
        Items: string list
        Locations: string list
        Quests: string list
        /// `MemberId`: party members in the fight who can act.
        Members: string list
        /// `TargetId`: the standing combatants on the other side from whoever gives the orders.
        Targets: string list
        /// `ExitId`: the places the party's visible exits lead to.
        Exits: string list
        /// `FighterId`: anyone in the fight here and not dead, on either side (a spell's targets).
        Fighters: string list
        /// `SpellId`: the spells offered this turn (#119; `offering`, from `Spellcasting.offeredCasters`), each once,
        /// sorted. Empty unless offered, which drops the cast kind and leaves the schema as it was before casts.
        Spells: string list
        /// `OwnerId` (the plotter's clocks, #30): the living non-players; the enum always starts with "nobody".
        Owners: string list
        /// `ObstacleId` (#135): the things here that the player's words name or that hold a DC (`Obstacles.offered`).
        /// Empty on most turns, and then a field of this type is left out of its object.
        Obstacles: string list
        /// `FeatureId`: the class features offered this turn (#27; `withFeatures`, from `ClassFeatures.offered`), each
        /// once, sorted. Empty unless offered, which drops the feature kind and leaves the schema as it was before.
        Features: string list
        /// `AttackTargetId` (the attack question, #180): whom an attack may be aimed at; the enum always ends with
        /// "NOBODY".
        AttackTargets: string list
        /// `PowerId` (the power question, #588): the hero's spells and features; the enum always ends with "NONE".
        Powers: string list
        /// `WieldId` (the attack question, #180): the attacker's own weapons; the enum always ends with "IMPROVISED"
        /// and "UNARMED".
        Wielded: string list
        /// `TurnId` (a round page's Resolver, #210): the turns code names, in turn order (`RoundTurns.ids`).
        Turns: string list
        /// `PromiseId` (#251): the promises still owed to the party (`Promises.opened`). Empty on most pages, which
        /// leaves `PayPromise` out of the schema.
        Promises: string list
        /// `HealerId` (#250): who here could tend a hurt member (`Care.healers`). Empty on most pages, which leaves
        /// `TendWound` out of the schema.
        Healers: string list
        /// `ReplierId` (#379): who here can answer the party; the enum always ends with "nobody". Empty when nobody can,
        /// and then the Resolver's `Reply` is left out of its object.
        Repliers: string list
        /// One of them answers, so "nobody" is no choice (#334, `JobVisit.speaker`).
        MustReply: bool
    }

    static member Empty =
        { Characters = []
          Items = []
          Locations = []
          Quests = []
          Members = []
          Targets = []
          Exits = []
          Fighters = []
          Spells = []
          Owners = []
          Obstacles = []
          Features = []
          AttackTargets = []
          Powers = []
          Wielded = []
          Turns = []
          Promises = []
          Healers = []
          Repliers = []
          MustReply = false }

    /// The spells these characters know, each once, sorted.
    static member spellsOf (world: World) (casters: CharacterId list) =
        casters
        |> List.choose world.Characters.TryFind
        |> List.collect (fun character -> character.Spells |> Option.map Set.toList |> Option.defaultValue [])
        |> List.distinct
        |> List.sort

    static member ofWorld(world: World) =
        let live (item: Item) = not (item.Tags.Contains "destroyed")

        { Ids.Empty with
            Characters = world.Characters.Keys |> Seq.map Id.character |> Seq.toList
            Items = world.Items.Values |> Seq.filter live |> Seq.map (fun item -> Id.item item.Id) |> Seq.toList
            Locations = world.Locations.Keys |> Seq.map Id.location |> Seq.toList
            Quests = world.Quests.Keys |> Seq.map Id.quest |> Seq.toList
            Promises = Promises.opened world |> List.map (fun promise -> Id.promise promise.Id)
            Healers = Care.healers world |> List.map (_.Id >> Id.character) }

    /// The ids the players' view may name (#247, the Interpreter's): `ofWorld` over `seen.World` without anyone,
    /// anything or any place a players'-view slice leaves out (`PlayersView.showsCharacter`, `showsItem`, `Unknown`). In
    /// `ofWorld`'s order, so a world with nothing hidden gives the same ids. Quests stay `ofWorld`'s: no Interpreter or
    /// orders type has a quest field, so their ids never reach a request (the slice's quest lines keep #239's rule).
    static member ofSeen(seen: PlayersView.Seen) =
        let world = seen.World
        let all = Ids.ofWorld world

        { all with
            Characters =
                world.Characters.Keys
                |> Seq.filter (PlayersView.showsCharacter seen)
                |> Seq.map Id.character
                |> Seq.toList
            Items =
                world.Items.Values
                |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed") && PlayersView.showsItem seen item.Id)
                |> Seq.map (fun item -> Id.item item.Id)
                |> Seq.toList
            Locations =
                world.Locations.Keys
                |> Seq.filter (fun place -> not (seen.Unknown.Contains place))
                |> Seq.map Id.location
                |> Seq.toList }

    /// These ids with these class features offered (#27; the keys from `ClassFeatures.offeredKeys`).
    member ids.withFeatures(keys: string list) = { ids with Features = keys }

    /// These ids with the spells of `casters` offered (#119; the casters from `Spellcasting.offeredCasters`).
    member ids.offering (world: World) (casters: CharacterId list) =
        { ids with
            Spells = Ids.spellsOf world casters }

    /// The ids for one call in a fight: the world's, plus the role lists. `side` is whoever gives the orders
    /// (PartySide for the combat Interpreter); their targets are the other side's.
    static member forFight (side: Side) (world: World) (combat: Combat) =
        let characters = List.map Id.character

        { Ids.ofWorld world with
            Members = CombatOrders.actors world combat PartySide |> characters
            Targets = CombatOrders.targets world combat side |> characters
            Exits = Commands.exits world |> List.map (fun exit -> Id.location exit.To) |> List.distinct
            Fighters = CombatOrders.fighters world combat |> characters }

/// A JSON object with its properties in this order (the order is part of the schema text, and so of the cassette).
let private node (properties: (string * JsonNode) list) = JsonObject(properties |> List.map KeyValuePair) :> JsonNode

let private text (value: string) = JsonValue.Create value :> JsonNode

let private objectSchema (properties: (string * JsonNode) list) =
    node
        [ "type", text "object"
          "properties", node properties
          "required", JsonArray(properties |> List.map (fst >> text) |> List.toArray)
          "additionalProperties", JsonValue.Create false ]

let private typeSchema (typeName: string) = node [ "type", text typeName ]

let private enumOf (values: string list) =
    node [ "type", text "string"; "enum", JsonArray(values |> List.map text |> List.toArray) ]

let private anyOf (schemas: JsonNode list) =
    match schemas with
    | [ one ] -> one
    | many -> node [ "anyOf", JsonArray(List.toArray many) ]

let private isOption (dataType: Type) =
    dataType.IsGenericType && dataType.GetGenericTypeDefinition() = typedefof<option<_>>

let private isList (dataType: Type) =
    dataType.IsGenericType
    && (let definition = dataType.GetGenericTypeDefinition() in
        definition = typedefof<list<_>> || definition = typedefof<Set<_>>)
    || dataType.IsArray

let private idEnum (ids: Ids) (dataType: Type) =
    if dataType = typeof<CharacterId> then
        Some ids.Characters
    elif dataType = typeof<ItemId> then
        Some ids.Items
    elif dataType = typeof<LocationId> then
        Some ids.Locations
    elif dataType = typeof<QuestId> then
        Some ids.Quests
    elif dataType = typeof<PromiseId> then
        Some ids.Promises
    elif dataType = typeof<HealerId> then
        Some ids.Healers
    elif dataType = typeof<ReplierId> then
        Some(if ids.MustReply then ids.Repliers else ids.Repliers @ [ Replies.nobody ])
    elif dataType = typeof<Place> then
        Some("here" :: ids.Locations)
    elif dataType = typeof<Destination> then
        Some("here" :: ids.Locations @ ids.Characters @ ids.Items)
    elif dataType = typeof<MemberId> then
        Some ids.Members
    elif dataType = typeof<TargetId> then
        Some ids.Targets
    elif dataType = typeof<ExitId> then
        Some ids.Exits
    elif dataType = typeof<FighterId> then
        Some ids.Fighters
    elif dataType = typeof<SpellId> then
        Some ids.Spells
    elif dataType = typeof<OwnerId> then
        Some(Notebook.nobody :: ids.Owners)
    elif dataType = typeof<ObstacleId> then
        Some ids.Obstacles
    elif dataType = typeof<FeatureId> then
        Some ids.Features
    elif dataType = typeof<AttackTargetId> then
        Some(ids.AttackTargets @ [ AttackChoice.Nobody ])
    elif dataType = typeof<PowerId> then
        Some(ids.Powers @ [ PlainPowers.NoPower ])
    elif dataType = typeof<TurnId> then
        Some ids.Turns
    elif dataType = typeof<WieldId> then
        Some(ids.Wielded @ [ AttackChoice.Improvised; AttackChoice.Unarmed ])
    else
        None

/// A field left out of its object when its id kind has no ids this turn, where any other field would take the whole
/// case with it: an optional `ObstacleId` (#135), or the Resolver's `Reply` (#379). The object is then the one it was before the field existed, so the
/// schema text is unchanged, and the missing field reads as None (Json.options).
let private leftOutWhenEmpty (ids: Ids) (dataType: Type) =
    dataType = typeof<ObstacleId option> && ids.Obstacles.IsEmpty
    || dataType = typeof<Reply option> && ids.Repliers.IsEmpty

/// The ids of one call and the union cases it hides on top of the `[<ModelHidden>]` ones (a union type and a case
/// name: StartFight on a round page, docs/combat-rounds.md §3.1).
type private Scope =
    { Ids: Ids
      Hidden: (Type * string) list }

/// A case the model may write in this call.
let private visible (scope: Scope) (unionCase: UnionCaseInfo) =
    unionCase.GetCustomAttributes(typeof<ModelHiddenAttribute>).Length = 0
    && not (scope.Hidden |> List.contains (unionCase.DeclaringType, unionCase.Name))

/// Free-string fields the grammar keeps to SRD data (#184), by record type and field name: the keys, then the none
/// word (`Srd.noKey`; no JSON null, since given a free string the Resolver wrote the string "null"). The F# field stays
/// `string option`, so stored answers read as before and code still checks the key (`Srd.chosen` reads the word).
/// Only the stat block (Ryan, 12 Dec): an `SrdKey` enum moved gear and treasure onto "none" and lost #133's pricing.
let private keyFields: ((Type * string) * string list) list =
    [ (typeof<NewCharacter>, "StatBlock"), Srd.statBlockKeys @ [ Srd.noKey ] ]

let private keyField (field: Reflection.PropertyInfo) =
    match field.DeclaringType with
    | null -> None
    | owner ->
        keyFields
        |> List.tryPick (fun ((keyOwner, name), keys) ->
            if keyOwner = owner && name = field.Name then Some keys else None)

/// A field whose None only means "written before it existed" (#311) or "not asked for" (#379): the model always chooses.
let private alwaysChosen (dataType: Type) = dataType = typeof<Pronouns option> || dataType = typeof<Reply option>

/// Largest list the model may write (ops per page, actions, items carried by a new character).
let maxItems = 16

/// The schema of a type with these ids, or None when it needs an id kind that has no ids this turn (an empty
/// enum can match nothing). None spreads outward through options, lists and record fields, and drops the
/// union case that holds it.
let rec private schemaOf (scope: Scope) (dataType: Type) : JsonNode option =
    match idEnum scope.Ids dataType with
    | Some [] -> None
    | Some values -> Some(enumOf values)
    | None ->
        if dataType = typeof<string> then
            Some(typeSchema "string")
        elif dataType = typeof<int> || dataType = typeof<int64> || dataType = typeof<uint64> then
            Some(typeSchema "integer")
        elif dataType = typeof<bool> then
            Some(typeSchema "boolean")
        elif dataType = typeof<float> || dataType = typeof<float32> || dataType = typeof<decimal> then
            Some(typeSchema "number")
        elif alwaysChosen dataType then
            schemaOf scope (dataType.GetGenericArguments()[0])
        elif isOption dataType then
            // An option over an id kind with no ids still has its None: only null fits (#153: an attack with no gear to
            // name is still an attack).
            match schemaOf scope (dataType.GetGenericArguments()[0]) with
            | Some inner -> Some(anyOf [ inner; typeSchema "null" ])
            | None when (idEnum scope.Ids (dataType.GetGenericArguments()[0])) = Some [] -> Some(typeSchema "null")
            | None -> None
        elif isList dataType then
            let item =
                match (if dataType.IsArray then dataType.GetElementType() else dataType.GetGenericArguments()[0]) with
                | null -> failwith $"Schema: no element type for {dataType.FullName}"
                | elementType -> elementType

            // Grammar-enforced cap: Gemma can fall into repeating one op until the output is cut off
            // (DECISIONS 8 Dec). Real pages never needed more than 10.
            schemaOf scope item
            |> Option.map (fun items ->
                node [ "type", text "array"; "items", items; "maxItems", JsonValue.Create maxItems ])
        elif FSharpType.IsRecord(dataType, true) then
            fieldsObj scope (FSharpType.GetRecordFields(dataType, true))
        elif FSharpType.IsUnion(dataType, true) then
            unionSchema scope dataType
        else
            failwith $"Schema: unsupported type {dataType.FullName}"

and private unionSchema scope unionType =
    let cases = FSharpType.GetUnionCases(unionType, true)

    // Single-case unions wrapping one value are written as the value itself.
    if cases.Length = 1 && cases[0].GetFields().Length = 1 then
        let only = cases[0].GetFields()
        schemaOf scope only[0].PropertyType
    else
        let cases = cases |> Array.filter (visible scope)

        let fieldless =
            cases
            |> Array.filter (fun unionCase -> unionCase.GetFields().Length = 0)
            |> Array.map _.Name
            |> Array.toList

        let withFields =
            cases
            |> Array.toList
            |> List.filter (fun unionCase -> unionCase.GetFields().Length > 0)
            |> List.choose (fun unionCase ->
                let fields = unionCase.GetFields()

                let body =
                    if fields.Length = 1 && FSharpType.IsRecord(fields[0].PropertyType, true) then
                        schemaOf scope fields[0].PropertyType
                    else
                        fieldsObj scope fields

                body |> Option.map (fun bodySchema -> objectSchema [ unionCase.Name, bodySchema ]))

        // Cases with fields first: the model leans toward whatever is listed first, and the fieldless ones
        // (NoRoll) are the lazy choice.
        match withFields @ (if fieldless.IsEmpty then [] else [ enumOf fieldless ]) with
        | [] -> None
        | all -> Some(anyOf all)

/// A record's (or a case's) fields as an object; None if any field has none. A key field (`keyFields`) is its enum.
and private fieldsObj scope (fields: Reflection.PropertyInfo array) =
    fields
    |> Array.toList
    |> List.filter (fun field -> not (leftOutWhenEmpty scope.Ids field.PropertyType))
    |> List.traverseOptionM (fun field ->
        match keyField field with
        | Some keys -> Some(field.Name, enumOf keys)
        | None -> schemaOf scope field.PropertyType |> Option.map (fun schema -> field.Name, schema))
    |> Option.map objectSchema

/// The schema for 'T with the given ids, hiding these cases (a union type and a case name) as well as the
/// `[<ModelHidden>]` ones; None when it has no valid shape (a fight with nobody left to give an order).
let tryForTypeHiding<'T> (hidden: (Type * string) list) (ids: Ids) =
    schemaOf { Ids = ids; Hidden = hidden } typeof<'T> |> Option.map _.ToJsonString()

/// `tryForTypeHiding` that fails when there is no valid shape.
let forTypeHiding<'T> (hidden: (Type * string) list) (ids: Ids) =
    match tryForTypeHiding<'T> hidden ids with
    | Some schema -> schema
    | None -> failwith $"Schema: {typeof<'T>.Name} has no valid shape with these ids"

/// The schema for 'T with the given ids, as a JSON string.
let forType<'T> (ids: Ids) = forTypeHiding<'T> [] ids

/// A schema with one top-level list field capped lower than `maxItems` (the round's orders: one per member who can
/// act). The schema unchanged if the field is not a top-level list.
let capTopList (field: string) (count: int) (schemaJson: string) =
    match JsonNode.Parse schemaJson with
    | null -> schemaJson
    | root ->
        match root["properties"] with
        | null -> schemaJson
        | properties ->
            match properties[field] with
            | null -> schemaJson
            | list ->
                list["maxItems"] <- JsonValue.Create(min count maxItems)
                root.ToJsonString()

/// A schema with one top-level list field held to exactly `count` items (a round page's turn lines, #210: one per
/// turn code names). The schema unchanged if the field is not a top-level list.
let exactTopList (field: string) (count: int) (schemaJson: string) =
    match JsonNode.Parse schemaJson with
    | null -> schemaJson
    | root ->
        match root["properties"] with
        | null -> schemaJson
        | properties ->
            match properties[field] with
            | null -> schemaJson
            | list ->
                list["minItems"] <- JsonValue.Create count
                list["maxItems"] <- JsonValue.Create count
                root.ToJsonString()

/// The Resolver's schema on a round page (#210): the world's ids, the turns told as the turn enum, one line each.
/// `speaker`: the foe who says a line (#399); with none the schema has no `Reply`.
let roundResolution (world: World) (speaker: CharacterId option) (round: RoundTurns.Round) =
    let turns = RoundTurns.ids round |> List.map Id.turn

    forType<RoundResolution>
        { Ids.ofWorld world with
            Turns = turns
            Repliers = speaker |> Option.map Id.character |> Option.toList
            MustReply = true
            Healers = [] }
    |> exactTopList "Turns" turns.Length

/// Case names of a union that survive with these ids and hidden cases (for prompts that list the allowed ops).
let casesHiding<'T> (hidden: (Type * string) list) (ids: Ids) =
    let scope = { Ids = ids; Hidden = hidden }

    FSharpType.GetUnionCases(typeof<'T>, true)
    |> Array.filter (visible scope)
    |> Array.filter (fun unionCase ->
        unionCase.GetFields()
        |> Array.forall (fun field ->
            leftOutWhenEmpty ids field.PropertyType || (schemaOf scope field.PropertyType).IsSome))
    |> Array.map _.Name
    |> Array.toList

/// Case names of a union that survive with these ids (for prompts that list the allowed ops).
let casesWithIds<'T> (ids: Ids) = casesHiding<'T> [] ids

/// Three short moves the reader might write next (#43): one bold, one careful, one strange. Offered as chips under the
/// quill and never written into the story. Three named fields, not a list, so the grammar asks for exactly three.
type Suggestions =
    { Bold: string
      Careful: string
      Strange: string }

/// The suggester's schema: the three moves, by name.
let suggestions = forType<Suggestions> Ids.Empty

/// A title for a chapter that has just begun (#113). One named field, so the grammar asks for exactly one string; the
/// words are checked in code (TablePrompts.tidyChapterTitle), not by the grammar.
type ChapterTitle = { Title: string }

/// The chapter titler's schema.
let chapterTitle = forType<ChapterTitle> Ids.Empty

/// The new place when the party-move question answers NEW (#182, Core PartyMove.Sketch).
let newPlace = forType<PartyMove.Sketch> Ids.Empty

/// The class someone takes up as they join the party (#224).
let companionClass = forType<CompanionCheck.Choice> Ids.Empty

/// The animal a stray is nearest to, as it joins the party (#319).
let companionAnimal = forType<CompanionCheck.Likeness> Ids.Empty

/// The chronicler's answer (#29): the new pages' account first, then the whole story with them folded in (field order
/// is the writing order). Lengths are checked in code (TablePrompts.tidyChronicle), not by the grammar: a grammar cap
/// (maxLength) would close the string mid-sentence and lose the newest pages just as a cut would (#152).
type ChronicleReply =
    { ThesePages: string
      WholeStory: string }

/// The chronicler's schema.
let chronicle = forType<ChronicleReply> Ids.Empty

/// The look writer's answer for a place or a thing the arc made (#243). A person's is `PersonLook.Draft` (#258).
type LookDraft = { Look: string }

/// The look writer's schema.
let look = forType<LookDraft> Ids.Empty

/// What a writing says (docs/design/paper-read.md).
type WritingDraft = { Says: string }

let writing = forType<WritingDraft> Ids.Empty

/// The look writer's schema for a person (#258).
let personLook = forType<PersonLook.Draft> Ids.Empty

/// The ids the plotter may name (#30): places and things as everywhere, but only living non-players as people (a clue
/// is never on a party member, and a clock is never theirs).
let plotIds (world: World) =
    let people =
        world.Characters.Values
        |> Seq.filter (fun character ->
            character.Kind = NonPlayer && character.Life <> Dead && not (World.isAway world character))
        |> Seq.map (fun character -> Id.character character.Id)
        |> Seq.toList

    { Ids.ofWorld world with
        Characters = people
        Owners = people }

/// The plotter's whole plan (#30): secrets, aims, then the scene, with the lists capped at what the notebook holds.
let plan (world: World) =
    forType<Plot.Plan>(plotIds world)
    |> capTopList "Secrets" Notebook.maxOpenSecrets
    |> capTopList "Aims" Notebook.maxRunningClocks

/// The plotter's next scene alone (#30): the usual refresh.
let nextScene = forType<Plot.NextScene> Ids.Empty

/// What the player-bot writes for the party's next turn (evals only, #122): one input, as a reader would type it.
type PlayerMove = { Input: string }

/// The player-bot's schema.
let playerMove = forType<PlayerMove> Ids.Empty

/// The follower's "set out for no place" (#469).
[<Literal>]
let nowhere = "nowhere"

/// The follower's move (#469): a place on the map to set out for, or `nowhere`, then its words.
type FollowerMove = { Go: string; Input: string }

/// The follower's schema, with the places that the map has a button for.
let followerMove (places: string list) =
    (objectSchema [ "Go", enumOf (nowhere :: places); "Input", typeSchema "string" ]).ToJsonString()

/// The classes a rolled party may take: the SRD classes the wizard offers (a suggested array and a kit in Core).
let worldClasses =
    Srd.classes
    |> List.map _.Key
    |> List.filter (fun key -> (Creation.suggested key).IsSome && (Creation.kit key).IsSome)

/// A whole new world and party from one line (#42): `Creation.WorldChoice`, narrowed where the grammar can keep the
/// answer inside what the wizard offers: `Class` is one of `worldClasses`, `ArtStyle` is the given style (the pictures
/// are tuned to it; the reader can still change it in the form), and the party holds at most `Creation.maxParty`. The
/// Standard Array, skills and expertise are left to the prompt, and Core checks them (Creation.opening).
let worldChoice (artStyle: string) =
    let schema =
        schemaOf { Ids = Ids.Empty; Hidden = [] } typeof<Creation.WorldChoice>
        |> Option.defaultWith (fun () -> failwith "Schema: WorldChoice has no shape")

    let properties (node: JsonNode) = (nonNull node["properties"]).AsObject()
    let world = properties schema
    world["ArtStyle"] <- enumOf [ artStyle ]
    let party = nonNull world["Party"]
    party["maxItems"] <- JsonValue.Create Creation.maxParty
    (properties (nonNull party["items"]))["Class"] <- enumOf worldClasses
    schema.ToJsonString()

/// The story-quality judge's verdict on one page and one quality (docs/evals.md "Story-quality judge", #33): the
/// evidence first, then the reason, then the score (evidence before the verdict, as in Holly's checklists).
type StoryVerdict =
    { Quote: string
      Reason: string
      Score: int }

/// The judge's scores, 1 to 5.
let verdictScores = [ 1..5 ]

/// The judge's schema: `StoryVerdict`, with `Score` limited to 1 to 5 in the grammar (an `int` alone is any integer).
let storyVerdict =
    let schema =
        schemaOf { Ids = Ids.Empty; Hidden = [] } typeof<StoryVerdict>
        |> Option.defaultWith (fun () -> failwith "Schema: StoryVerdict has no shape")

    (nonNull schema["properties"])["Score"] <-
        node
            [ "type", text "integer"
              "enum",
              JsonArray(verdictScores |> List.map (fun score -> JsonValue.Create score :> JsonNode) |> List.toArray) ]

    schema.ToJsonString()

/// The DM's answer to a player's question at the table (#120): any new facts it sets (none when it only repeats what
/// is known), then the answer that tells them. The facts come first so the answer is written from them (#124: with the
/// answer first, "a short distance" was told and "roughly fifty feet" stored). Code checks each fact (Ask.settle) and
/// stores the aside; a refused fact turns the answer into "you can't tell from here".
type Told =
    { NewFacts: Ask.TableFact list
      Answer: string }

/// A question only a roll can settle ("is he lying?", "are there traps?"): the skill that would settle it, then a
/// short line saying so. Code offers the roll as a `/check` command (Ask.checkOffer) that turns a page as usual.
type CheckNeeded = { Skill: Skill; Answer: string }

/// The kind of answer comes first, so the model decides whether a roll is needed before it writes. Every case is an
/// object (a bare-string or null choice was the model's lazy pick, DECISIONS 7 Dec). NeedsCheck is listed first, as the
/// prompt asks that decision first: with Told first Gemma never offered a check (#124). Stored as an aside on the
/// latest page (Store.appendAside).
type TableAnswer =
    | NeedsCheck of CheckNeeded
    | Told of Told

/// The asker's whole reply.
type TableReply = { Reply: TableAnswer }

/// The ids a table answer may describe: only what the players can see (Ask.visible), never a place (a place keeps
/// its description), so the grammar itself cannot name anything hidden.
let tableIds (world: World) =
    let characters, items, quests = Ask.visible world

    { Ids.Empty with
        Characters = characters |> List.map Id.character
        Items = items |> List.map Id.item
        Quests = quests |> List.map Id.quest }

/// The asker's schema for this world.
let tableReply (world: World) = forType<TableReply>(tableIds world)

// ---------- The story arc (#211, docs/design/story-arc.md §6, §8) ----------

/// The node at `path` (property names; a list's step goes into its items), changed in place; the schema unchanged if
/// the path is not there.
let private atPath (path: string list) (change: JsonNode -> unit) (schemaJson: string) =
    let rec walk (node: JsonNode) (path: string list) =
        match path with
        | [] -> change node
        | name :: rest ->
            let inner =
                match node["items"] with
                | null -> node
                | items -> items

            match inner["properties"] with
            | null -> ()
            | properties ->
                match properties[name] with
                | null -> ()
                | child -> walk child rest

    match JsonNode.Parse schemaJson with
    | null -> schemaJson
    | root ->
        walk root path
        root.ToJsonString()

/// The field at `path` held to these words.
let private enumAt (path: string list) (values: string list) =
    atPath path (fun node ->
        let parent = node.Parent

        match parent with
        | :? JsonObject as properties ->
            let name = node.GetPropertyName()
            properties[name] <- enumOf values
        | _ -> ())

/// The list at `path` held to between `least` and `most` items.
let private sizeAt (path: string list) (least: int) (most: int) =
    atPath path (fun node ->
        node["minItems"] <- JsonValue.Create least
        node["maxItems"] <- JsonValue.Create(min most maxItems))


/// Call 1, the spine: three acts, each front with 3 to 5 steps, a few cast entries.
let arcSpine =
    forType<ArcDraft.Spine> Ids.Empty
    |> sizeAt [ "Acts" ] StoryArc.actCount StoryArc.actCount
    |> sizeAt [ "Cast" ] 1 8
    |> sizeAt [ "Opening"; "Present" ] 0 3
    |> sizeAt [ "Acts"; "Front"; "Steps" ] StoryArc.minSteps StoryArc.maxSteps
    |> sizeAt [ "Acts"; "TurningPoint"; "Needs" ] 0 3

/// The places a sequel may start at (#223).
let newPlaces = forType<ArcDraft.NewPlaces> Ids.Empty |> sizeAt [ "Places" ] 6 6

/// The last act's moment, written again (docs/design/deed-turns.md).
let reworded = forType<ArcDraft.Reworded> Ids.Empty

/// Call 2, one act's detail: `nodes` node beats (StoryArc.nodesOf) and at most one more new cast entry than that.
let arcDetail (nodes: int) =
    forType<ArcDraft.Detail> Ids.Empty
    |> sizeAt [ "Beats" ] nodes nodes
    |> sizeAt [ "Cast" ] 0 (nodes + 1)
    |> sizeAt [ "Beats"; "Needs" ] 0 3

/// Call 2 for an act with a land of its own (#365): each beat's place is one of these.
let arcAct (nodes: int) (places: string list) =
    forType<ArcDraft.PlacedDetail> Ids.Empty
    |> sizeAt [ "Beats" ] nodes nodes
    |> sizeAt [ "Cast" ] 0 (nodes + 1)
    |> enumAt [ "Beats"; "Place" ] places
    |> sizeAt [ "Beats"; "Needs" ] 0 3

/// Call 3, routes: each of these beats (by key) once, three routes each, every site a cast name or anywhere.
let arcRoutes (beats: string list) (sites: string list) =
    forType<ArcDraft.Routes> Ids.Empty
    |> sizeAt [ "Beats" ] beats.Length beats.Length
    |> enumAt [ "Beats"; "Beat" ] beats
    |> sizeAt [ "Beats"; "Routes" ] StoryArc.routes StoryArc.routes
    |> enumAt [ "Beats"; "Routes"; "Via" ] (sites @ [ StoryArc.anywhere ])

/// An act's events in the night (#338): each After from this list, each Who one of these people or nobody.
let nights (afters: string list) (people: string list) =
    forType<Night.NightDraft.Nights> Ids.Empty
    |> sizeAt [ "Nights" ] 1 Night.maxNights
    |> enumAt [ "Nights"; "After" ] afters
    |> enumAt [ "Nights"; "Who" ] (people @ [ StoryArc.nobody ])

/// The words a reviser's fields may hold (§8), built by code from the arc and the world.
type ReviseIds =
    {
        /// Waiting beats of the current and later acts.
        Beats: string list
        /// Of them, those that may be reworded, recast or moved: all, but in a campaign file's story only a lost one (#576).
        Open: string list
        /// Waiting node beats of the current act and later ones (a lost turning point's replacement).
        Nodes: string list
        /// Every cast key.
        Cast: string list
        /// Unbound cast keys (ReplaceCast).
        Unbound: string list
        /// Ids of the living non-players, places and things in the world that are not cast.
        World: string list
        /// The acts from the current one on.
        Acts: int list
        ActBreak: bool
    }

/// The reviser's schema: one list per edit kind, every key an enum; lists with nothing to name, and `Beats` and
/// `Throughline` outside an act break, hold no items.
let arcRevision (ids: ReviseIds) =
    let refer = ids.Cast @ ids.World
    let capped field = sizeAt [ field ] 0 3

    // A list this trigger may not use, or with nothing to name, is held to no items rather than left out: the
    // reply must still carry every field to be read (the smoke run, 17 Dec: every reply was unreadable).
    let keep (field: string) (values: string list) (schema: string) =
        if values.IsEmpty then sizeAt [ field ] 0 0 schema else schema

    forType<ArcDraft.Revision> Ids.Empty
    |> enumAt [ "Rewords"; "Beat" ] (ids.Open @ [ "none" ])
    |> enumAt [ "Routes"; "Beat" ] (ids.Beats @ [ "none" ])
    |> enumAt [ "Routes"; "Via" ] (refer @ [ StoryArc.anywhere ])
    |> enumAt [ "Recasts"; "Beat" ] (ids.Open @ [ "none" ])
    |> enumAt [ "Recasts"; "From" ] (ids.Cast @ [ "none" ])
    |> enumAt [ "Recasts"; "Toward" ] (refer @ [ "none" ])
    |> enumAt [ "Replacements"; "Cast" ] (ids.Unbound @ [ "none" ])
    |> enumAt [ "Owners"; "Owner" ] (refer @ [ StoryArc.nobody ])
    |> enumAt [ "Moves"; "Beat" ] (ids.Open @ [ "none" ])
    |> atPath [ "Turns" ] (fun node ->
        match node["items"] with
        | null -> ()
        | _ -> node["items"] <- enumOf (ids.Nodes @ [ "none" ]))
    |> atPath [ "Beats"; "Needs" ] (fun node -> node["items"] <- enumOf (refer @ [ "none" ]))
    |> capped "Rewords"
    |> capped "Routes"
    |> capped "Recasts"
    |> capped "Replacements"
    |> capped "Owners"
    |> capped "Moves"
    |> capped "Turns"
    |> sizeAt [ "Beats" ] 0 3
    |> sizeAt [ "Throughline" ] 0 1
    |> keep "Rewords" ids.Open
    |> keep "Routes" ids.Beats
    |> keep "Recasts" ids.Open
    |> keep "Replacements" ids.Unbound
    |> keep "Moves" ids.Open
    |> keep "Turns" ids.Nodes
    |> (if ids.ActBreak then id else sizeAt [ "Beats" ] 0 0 >> sizeAt [ "Throughline" ] 0 0)

// ---------- The quest builder (#222, docs/design/quest-builder.md) ----------

/// The nearest fantasy form of an answer that does not fit.
type BriefOffer = { Offer: string }

let briefOffer = forType<BriefOffer> Ids.Empty

/// The brief with its gaps filled (Brief.ofDraft checks it).
let briefDraft =
    forType<Brief.Draft> Ids.Empty
    |> sizeAt [ "People" ] 1 Brief.maxPeople
    |> sizeAt [ "Places" ] 1 Brief.maxPlaces

// ---------- The person asked (#263, docs/design/npc-question.md section 3) ----------

/// The reader's reply. Field order is the reasoning order (thinking is off).
type AskedReply =
    { Person: string
      Way: Asked.Way
      Want: Asked.Want
      Thing: string }

/// The reader's schema: the people offered and the word for nobody, the things they hold and the word for none.
let askedReply (people: string list) (things: string list) =
    forType<AskedReply> Ids.Empty |> enumAt [ "Person" ] people |> enumAt [ "Thing" ] things
