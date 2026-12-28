/// The rows of the roll tables (#364, docs/design/roll-tables.md): the parts code rolls when it builds a world, which
/// the model then puts into words. Written for this app; nothing in play reads them yet. Texts name nobody: a person is
/// "somebody", a trade or a look, and `{other}`, `{thing}` and `{place}` stand for other rolled parts.
module RPGGen.Core.Tables.Rows

open RPGGen.Core

/// Where a row fits. An empty list on a row means anywhere, a city and a mine included.
[<RequireQualifiedAccess>]
type Setting =
    | City
    | Coast
    /// Rivers, lakes and marsh.
    | Water
    | Farm
    | Mountain
    /// Under the ground.
    | Under
    | Wild

/// What a world must have for the row to work in it. Most rows need nothing.
[<RequireQualifiedAccess>]
type Need =
    | Magic
    | Gods
    /// A tone that holds people in chains, poisoned or forced from their homes, or the dead laid in the street. A gentle
    /// world has none of it.
    | Harsh

/// Whether a row fits a place with these settings.
let suits (rowSettings: Setting list) (settings: Set<Setting>) =
    rowSettings.IsEmpty || rowSettings |> List.exists settings.Contains

/// Whether a world has all that a row needs.
let allowed (needs: Need list) (world: Set<Need>) = needs |> List.forall world.Contains

/// The trouble at the heart of a story. `Driver` starts with "to" or "because" and suits anybody: who is behind it is
/// rolled apart. `Settings`: where all that it speaks of can be found, such as a sea or farms.
type Threat =
    { What: string
      Driver: string
      Settings: Setting list
      Needs: Need list }

/// What somebody could do about a want for them. `Private`: nobody can do it for them.
[<RequireQualifiedAccess>]
type WantKind =
    | Fetch
    | Deliver
    | Bring
    | FindOut
    | WinOver
    | MakePeace
    | Guard
    | PutRight
    | Private

/// Small and private: "to get back {thing}". Never a scheme.
type Want =
    { Kind: WantKind
      Text: string
      Needs: Need list }

[<RequireQualifiedAccess>]
type SecretKind =
    /// A thing or a person is at a place.
    | Hid
    | Took
    | NotWho
    | Paid
    | Caused
    | Kin
    | Saw
    | Owes
    | Promised
    | Knows

/// Reads on from the person's name: "hid {thing} at {place}".
type Secret =
    { Kind: SecretKind
      Text: string
      Needs: Need list }

type Trade =
    { Trade: string
      Settings: Setting list }

/// The names of one sound: any start with any end, but for the clumsy ones struck out by hand.
type NameFamily =
    { Key: string
      Sound: string
      Starts: string list
      Ends: string list
      Struck: string list }

/// What a map can draw a place as: the names of World.PlaceKind (#340), which takes its place once it is in v2.
[<RequireQualifiedAccess>]
type PlaceKind =
    | Building
    | Town
    | Wood
    | Under
    | Ruin
    | Water
    | Road
    | Camp
    | Height
    | Open
    | Other

/// A kind of place, never a named one.
type Place =
    {
        Name: string
        Map: PlaceKind
        Land: Terrain
        Safe: bool
        /// People come and go, and might have work to offer.
        Hub: bool
        Settings: Setting list
        Trades: string list
        /// Worth seeing.
        See: string
        /// Worth asking about.
        Ask: string
        Needs: Need list
    }

/// The kinds of `RoadKind` (World.fs), without what code adds to them.
[<RequireQualifiedAccess>]
type MetKind =
    | Traveller
    | News
    | Need
    | Sight
    | Find
    | Weather
    | Threat

/// Somebody to talk to: a look, never a name.
type Met = { Look: string; Pronouns: Pronouns }

/// Something that stops a journey (#348).
type OnRoad =
    {
        /// Saved stories may keep it: never renamed, never used again for another row.
        Id: string
        Kind: MetKind
        /// None: any land.
        Land: Terrain option
        /// The kind of place needed at an end of the road; empty: any.
        Ends: PlaceKind list
        Text: string
        /// What the page says of it, word for word, after the Narrator's walk: past tense, one or two sentences, none of
        /// the heroes in it, and nothing that is only at stake told as done. None: the Narrator tells it (weather, threats).
        Told: string option
        /// What is at stake if they stop.
        Choice: string
        People: Met list
        /// They could take the party along.
        Ride: bool
        /// It could go badly for somebody.
        Risk: bool
        /// An SRD stat block's key, for a threat. Code rolls how many.
        Foe: string option
        Needs: Need list
    }

[<RequireQualifiedAccess>]
type CampKind =
    /// Has `{person}` once.
    | Visitor
    /// Somebody already in the party; has `{person}` once.
    | Companion
    | Dream
    | Sign

[<RequireQualifiedAccess>]
type CampMoment =
    | Night
    | Waking
    | Either

[<RequireQualifiedAccess>]
type Shelter =
    | Indoors
    | Outdoors
    | Either

/// A seed for something in the night or on waking (#338), never a whole event.
type AtCamp =
    { Kind: CampKind
      Moment: CampMoment
      Shelter: Shelter
      Settings: Setting list
      Text: string
      Needs: Need list }

[<RequireQualifiedAccess>]
type Truth =
    | True
    | Half
    | False

/// What people say, and what is so.
type Rumour =
    { Truth: Truth
      Text: string
      Really: string
      Settings: Setting list
      Needs: Need list }

[<RequireQualifiedAccess>]
type ThingKind =
    | Plain
    /// Worth a little money; code sets how much.
    | Treasure
    /// A weapon or armour, by its SRD key.
    | Gear of string

/// `Nature` can fill `{thing}`: "a ledger with a page cut out".
type Thing =
    { Kind: ThingKind
      Nature: string
      Past: string
      Settings: Setting list
      Needs: Need list }

/// Who has the thing that a trouble is about when the job is offered.
[<RequireQualifiedAccess>]
type ThingAt =
    | Place
    /// The first of the two people there.
    | First
    /// The party carries it there.
    | Party

/// How one sees that the job is done.
[<RequireQualifiedAccess>]
type TroubleEnd =
    /// A thing is in somebody's hands.
    | Thing
    /// The thing is in the hands of the one who asks, and that is all.
    | Brought
    /// The same, and something more is so: it is signed, or its seal is unbroken.
    | BroughtSo
    /// Somebody agrees, comes along or lets go.
    | Person
    /// Something at the place is changed.
    | Place
    /// The one who asks has an answer.
    | Answer

/// Which of the two people at a trouble's place does not want the goal met.
[<RequireQualifiedAccess>]
type Against =
    | First
    | Second

/// Somebody at the place of a trouble, and what they want there.
type Side = { Who: Met; Wants: string }

/// What lies behind a place's `Ask` (#272, docs/design/jobs-place.md): who asks a party for help with it, and what is so. Its texts
/// say `{asker}`, `{first}`, `{second}` (the people, in that order) and `{place}`. A seed, not a story: nothing says how it goes.
type Trouble =
    {
        /// A place's `Name`.
        Place: string
        /// The land of the towns that can offer it: where all that it speaks of can be found, such as salt pans or a court.
        /// Empty: wherever its place is.
        Settings: Setting list
        Title: string
        /// Somebody in the town, whom the trouble touches.
        Asker: Met
        /// What it costs the asker, as they believe it. The player hears it.
        Why: string
        /// What they ask: what, where, and when it is done. The player hears it.
        Goal: string
        /// The party's own part, done: what others do afterwards is no part of it. Read after "that", on the page too.
        Done: string
        End: TroubleEnd
        Thing: (string * ThingAt) option
        First: Side
        Second: Side
        /// Who stands in the way of the goal, for as long as the party has not heard them (#334).
        Against: Against
        /// What is so. Known at the place, never in the offer.
        Really: string
        /// What one can see or find there that gives it away.
        Shown: string
        /// Anybody who walks in can see it. False: it is in a drawer or behind a door, so somebody has to look.
        InView: bool
        Pay: JobPay
    }

/// The kind of thing somebody does at a shut way (`ShutWay`).
[<RequireQualifiedAccess>]
type Deed =
    | Move
    | Break
    | Climb
    | Swim
    | Cover
    | Light
    | Water
    | Block
    | Lure
    | Sound
    | Wait

/// One honest way past. The author had it in mind; the player and the model never see it.
type Approach =
    {
        Deed: Deed
        /// Reads on from a hero's name: "lights damp grass under the gate".
        Text: string
        /// What it takes from a pack. Empty: the place, hands and clothes are enough.
        Gear: string list
    }

/// A place off the road with something in the way, and the place behind it (#459, docs/design/shut-ways.md). One person wrote
/// both, so they fit. It waits there: a party that walks on loses nothing.
type ShutWay =
    {
        /// Saved stories may keep it: never renamed, never used again for another row.
        Id: string
        Place: string
        Map: PlaceKind
        Land: Terrain
        Settings: Setting list
        /// What the party sees: what is in the way, and what lies behind it.
        See: string
        /// The state of the world that opens it, never a method: "the party can ...".
        Effect: string
        /// For the judge of a try only: how the thing works, and what it does not react to.
        Note: string
        /// What one notices there, in this order, one a page. Neither says what to do.
        Clues: string list
        Ways: Approach list
        /// Tries that sound well and do not work, by the note. They read on from a name, as the ways do.
        Vain: string list
        /// The place behind it, in sight from the start.
        Beyond: string
        BeyondMap: PlaceKind
        BeyondSee: string
        /// What there is to find there: fills a slot, as a thing does.
        Find: string
        /// Who had it, and why it matters to somebody still living.
        Past: string
        Needs: Need list
    }

/// Where a place of a region lies: under the open sky or in the streets, or in the part below.
[<RequireQualifiedAccess>]
type Part =
    | Here
    | Below

/// A place that belongs to one region (#514).
type RegionPlace =
    {
        Name: string
        Map: PlaceKind
        Land: Terrain
        Safe: bool
        /// People come and go, and might have work to offer.
        Hub: bool
        Part: Part
        /// Who is found there. Empty where nobody lives.
        Trades: string list
        See: string
        Ask: string
    }

/// A way into the region and out of it.
type RegionWay =
    {
        Text: string
        /// The `Id` of the region it leads to, if there is a row for it.
        To: string option
        /// What the player sees when it cannot be used yet: "The pass lies under snow." What opens it is code's. None: open.
        Shut: string option
    }

/// What the heroes of a story are after (#514, #469).
[<RequireQualifiedAccess>]
type AimKind =
    | FindSomebody
    | GetThing
    | StopThing
    | GetOut
    | WinOver
    /// Who did it, or what is going on.
    | FindOut

/// What a land is made of, and so what may come from it.
[<RequireQualifiedAccess>]
type Nature =
    | Heat
    | Cold
    | Dark
    | Sea
    | FreshWater
    | Dry
    | Heights
    | Crowds
    | Empty

/// What a place can do for a story.
[<RequireQualifiedAccess>]
type PlaceUse =
    | Hides
    | Guards
    /// It stands in the way.
    | Bars
    /// Somebody there tells.
    | Betrays
    /// People meet there.
    | Gathers
    | Shelters
    /// One sees far there, or learns something.
    | Shows

/// The region's own trouble, tied to the story by its one slot: {person} or {thing}.
type RegionTrouble =
    {
        /// Without a name: "the crane man".
        Who: string
        /// "to have {thing} walled up before the owners hear of it"
        Wants: string
    }

type PlaceUses = { Place: string; Does: PlaceUse list }

/// How a story is tied to the region, so that the land serves it.
type RegionTies =
    {
        /// The aims that it serves well.
        Aims: AimKind list
        Has: Nature list
        /// What would be odd here. For code's own choice only: a campaign may have it, where somebody can tell why.
        Never: Nature list
        Troubles: RegionTrouble list
        /// The places that do something for a story.
        Uses: PlaceUses list
    }

type RegionDanger =
    {
        Text: string
        /// An SRD stat block's key. None: the danger is no creature, or no block fits it.
        Foe: string option
        /// The party level from which it is a fair danger.
        Level: int
    }

/// Land enough for one act (#514, docs/design/regions.md).
type RegionRow =
    {
        /// Saved stories may keep it: never renamed, never used again for another row.
        Id: string
        Name: string
        /// None: a row of ours, whose names are only kinds of place. Some: a known world, from the player's own files; its
        /// names are proper names and stay as they are.
        World: string option
        /// What the land is like.
        Land: string
        Tone: string
        Settings: Setting list
        Needs: Need list
        Places: RegionPlace list
        /// What the player sees at the way to the part below, if it can be shut.
        BelowShut: string option
        Ways: RegionWay list
        Dangers: RegionDanger list
        /// None: not written yet.
        Ties: RegionTies option
    }

/// Two of our regions that lie beside each other (#365). The road between them goes both ways.
type NeighbourRow =
    {
        /// The `Id` of one region, and of the other.
        One: string
        Other: string
        /// How long the road is, on foot.
        Days: int
        /// Why they lie there, by the ways that the rows tell of.
        Why: string
    }

/// How a book can begin (#514): a short scene in one place, with a way out that leads into a region.
type OpeningRow =
    {
        /// Saved stories may keep it: never renamed, never used again for another row.
        Id: string
        /// Where it begins, as a kind of place: "night ferry".
        Place: string
        Map: PlaceKind
        /// What goes on there as the book opens.
        Happens: string
        /// The way out that ends it once the party takes it: "The ferry ties up at the quay."
        Ends: string
        /// What points the party on. It cannot name the region, which is picked apart.
        Leads: string
        Settings: Setting list
        Needs: Need list
    }

/// Every name of a family.
let names (family: NameFamily) : string list =
    let struck = Set.ofList family.Struck

    [ for start in family.Starts do
          for ending in family.Ends do
              if not (struck.Contains(start + ending)) then
                  start + ending ]
