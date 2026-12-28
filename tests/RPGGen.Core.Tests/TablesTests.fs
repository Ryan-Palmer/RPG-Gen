/// The roll tables (#364, docs/design/roll-tables.md): each row has the shape its readers need, and no two are alike.
module RPGGen.Core.Tests.TablesTests

open System.Text.RegularExpressions
open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows

let private threats = Threats.threats
let private wants = Wants.wants
let private secrets = Secrets.secrets
let private places = Places.places
let private met = OnTheRoad.met
let private seeds = Camp.seeds
let private rumours = Rumours.rumours
let private things = Things.things

/// Each table's rows, as the words that tell one from another; and the slots its texts may have.
let private tables =
    [ "threats", threats |> List.map (fun row -> $"{row.What} {row.Driver}"), []
      "wants", wants |> List.map _.Text, [ "{other}"; "{thing}"; "{place}" ]
      "secrets", secrets |> List.map _.Text, [ "{other}"; "{thing}"; "{place}" ]
      "manners", Manners.manners, []
      "places", places |> List.map (fun row -> $"{row.Name}. {row.See} {row.Ask}"), []
      "road", met |> List.map (fun row -> $"{row.Text} {row.Choice}"), [ "{place}" ]
      "camp", seeds |> List.map _.Text, [ "{person}" ]
      "rumours", rumours |> List.map (fun row -> $"{row.Text} {row.Really}"), [ "{other}"; "{thing}"; "{place}" ]
      "things", things |> List.map (fun row -> $"{row.Nature}. {row.Past}"), [] ]

/// The people of the side jobs.
let private ofJobs =
    Troubles.troubles |> List.collect (fun row -> [ row.Asker; row.First.Who; row.Second.Who ])

let private settings =
    [ Setting.City
      Setting.Coast
      Setting.Water
      Setting.Farm
      Setting.Mountain
      Setting.Under
      Setting.Wild ]

let private words (text: string) = Regex.Matches(text, @"[\w'-]+").Count

let private slots (text: string) = [ for found in Regex.Matches(text, @"\{[^}]*\}?") -> found.Value ]

/// The telling words, roughly without their endings.
let private stems (text: string) =
    [ for found in Regex.Matches(text.ToLowerInvariant(), "[a-z]+") -> found.Value ]
    |> List.filter (fun word -> word.Length > 3)
    |> List.map (fun word -> Regex.Replace(word, "(ing|ers|er|ed|es|s)$", ""))
    |> Set.ofList

let private overlap one other = float (Set.intersect one other).Count / float (Set.union one other).Count

/// The pairs of rows that share most of their telling words.
let private alike (rows: string list) =
    let stemmed = rows |> List.map (fun row -> row, stems row) |> List.indexed

    [ for index, (row, one) in stemmed do
          for _, (other, second) in List.skip (index + 1) stemmed do
              if one.Count > 2 && overlap one second > 0.5 then
                  row, other ]

/// Stock words, clocks, and the marks our texts do without.
let private unwanted =
    Regex(
        @"\b(hooded|cloaked|prophec\w*|necromancer\w*|amulets?|runes?|eerie|ominous|mysterious\w*|ancient|deadline|hurry|too late|before dawn|by tomorrow)\b|[;–—]",
        RegexOptions.IgnoreCase
    )

let private none (rows: 'row list) message = Expect.isEmpty rows message

let private isSentence (text: string) =
    text.Length > 1
    && text = text.Trim()
    && not (System.Char.IsLower text[0])
    && Regex.IsMatch(text, @"[.?!]['""]?$")

[<Tests>]
let tests =
    testList
        "Roll tables (#364)"
        [ test "every table is long enough" {
              for name, rows, _ in tables do
                  Expect.isGreaterThanOrEqual rows.Length 70 name

              Expect.isGreaterThanOrEqual Trades.trades.Length 90 "trades"
          }

          test "no table has a row twice, or two rows much alike" {
              for name, rows, _ in tables do
                  Expect.equal (List.distinct rows).Length rows.Length name

                  none (alike rows) name

              let trades = Trades.trades |> List.map _.Trade
              Expect.equal (List.distinct trades).Length trades.Length "trades"

              for name, short in
                  [ "places", places |> List.map _.Name
                    "things", things |> List.map _.Nature
                    "threats", threats |> List.map _.Driver ] do
                  Expect.equal (List.distinct short).Length short.Length name
          }

          test "plain words, no stock ones, no clocks, only the slots a table may have" {
              for name, rows, allowed in tables do
                  none (rows |> List.filter unwanted.IsMatch) $"{name}: a word we do without"
                  none (rows |> List.filter (slots >> List.except allowed >> List.isEmpty >> not)) $"{name}: slots"
                  none (rows |> List.filter (fun row -> (slots row).Length > 2)) $"{name}: at most two slots"
                  none (rows |> List.filter (fun row -> words row > 70)) $"{name}: too long"
          }

          test "threats, wants, secrets and manners read on from a name" {
              none (threats |> List.filter (_.What >> isSentence >> not)) "what is a sentence"
              none (threats |> List.filter (fun row -> not (Regex.IsMatch(row.Driver, "^(to|because) ")))) "driver"
              none (wants |> List.filter (fun row -> not (row.Text.StartsWith "to "))) "wants start with to"

              for text in (wants |> List.map _.Text) @ (secrets |> List.map _.Text) @ Manners.manners do
                  Expect.isTrue (System.Char.IsLower text[0]) text
                  Expect.isFalse (text.EndsWith '.') text

              let atPlaces = secrets |> List.filter _.Text.Contains("{place}")
              Expect.isGreaterThanOrEqual atPlaces.Length 30 "enough secrets lead to a place"
          }

          test "threats: a gentle world of any one setting, without magic or gods, has enough of them" {
              for setting in settings do
                  let fitting =
                      threats
                      |> List.filter (fun row ->
                          suits row.Settings (Set.singleton setting) && allowed row.Needs Set.empty)

                  Expect.isGreaterThanOrEqual fitting.Length 12 $"{setting}"
          }

          test "places: enough for every setting, and all that a place needs" {
              for setting in settings do
                  let fitting = places |> List.filter (fun row -> suits row.Settings (Set.singleton setting))
                  Expect.isGreaterThanOrEqual fitting.Length 30 $"{setting}"

              for row in places do
                  Expect.isTrue (row.Trades.Length >= 2 && row.Trades.Length <= 3) row.Name
                  Expect.isTrue (isSentence row.See && isSentence row.Ask) row.Name
                  Expect.isLessThanOrEqual (words row.Name) 4 row.Name
          }

          test "people: as many she as he, and one in nine they, as Pronouns.deal has it" {
              let hand = Pronouns.deal (Rng.seeded 1UL)

              // A threat's people are never drawn: code makes its foes.
              let onTheRoad = met |> List.filter (_.Kind.IsThreat >> not) |> List.collect _.People

              for name, people in [ "jobs", ofJobs; "road", onTheRoad ] do
                  let share pronouns all =
                      float (all |> List.filter ((=) pronouns) |> List.length) / float (List.length all)

                  for pronouns in List.distinct hand do
                      Expect.floatClose
                          { absolute = 0.03; relative = 0.0 }
                          (people |> List.map _.Pronouns |> share pronouns)
                          (share pronouns hand)
                          $"{name}: {pronouns}"
          }

          test
              "people: the first word of a look that says she or he agrees with the pronouns, and nobody who is they has one" {
              // Not "his wife" or "her old father", who are kin of another in the row, nor "speaking to her".
              let word =
                  Regex(
                      @"\b(?:(?<she>she|(?<!to )her(?! (old )?father)|\w*woman|girl|widow|bride|\w*wife|\w*maid|laundress|seamstress|actress)|(?<he>he|his(?! (wife|cousin))|him|\w*man(?!')|boy|widower|groom))\b",
                      RegexOptions.IgnoreCase
                  )

              for person in ofJobs @ (met |> List.collect _.People) do
                  let found = word.Match person.Look

                  match person.Pronouns with
                  | Pronouns.She -> Expect.isFalse found.Groups["he"].Success person.Look
                  | Pronouns.He -> Expect.isFalse found.Groups["she"].Success person.Look
                  | Pronouns.They
                  | Pronouns.It -> Expect.isFalse found.Success person.Look
          }

          test "the road: ids once each, and each kind keeps its rules" {
              Expect.equal (met |> List.distinctBy _.Id).Length met.Length "ids"
              none (met |> List.filter (fun row -> not (Regex.IsMatch(row.Id, "^[a-z]+(-[a-z]+){1,2}$")))) "id's form"

              for row in met do
                  Expect.isTrue (isSentence row.Text) row.Id
                  Expect.isLessThanOrEqual (words row.Text) 45 row.Id

                  match row.Kind with
                  | MetKind.Traveller
                  | MetKind.News
                  | MetKind.Need -> Expect.isTrue (row.People.Length >= 1 && row.People.Length <= 3) row.Id
                  | MetKind.Sight
                  | MetKind.Find
                  | MetKind.Weather -> Expect.isEmpty row.People row.Id
                  | MetKind.Threat -> Expect.isLessThanOrEqual row.People.Length 3 row.Id

                  Expect.isLessThanOrEqual (slots row.Text).Length (if row.Kind = MetKind.News then 1 else 0) row.Id
                  Expect.isEmpty (slots row.Choice) row.Id
                  Expect.isTrue (row.Kind = MetKind.Traveller || not row.Ride) $"{row.Id}: a ride"
                  Expect.equal row.Foe.IsSome (row.Kind = MetKind.Threat) $"{row.Id}: a foe"
                  Expect.isTrue (row.Foe |> Option.forall (Srd.tryStatBlock >> Option.isSome)) $"{row.Id}: stat block"

                  if List.contains row.Foe [ Some "skeleton"; Some "zombie" ] then
                      Expect.contains row.Needs Need.Magic row.Id

              // What the page says of them, word for word.
              for row in met do
                  Expect.equal
                      row.Told.IsNone
                      (row.Kind = MetKind.Weather || row.Kind = MetKind.Threat)
                      $"{row.Id}: told"

                  for told in Option.toList row.Told do
                      let unquoted = Regex.Replace(told, "'[A-Z][^']*[.!?]'", "it")
                      let sentences = Regex.Matches(unquoted, "[.!?]( |$)").Count
                      Expect.isTrue (sentences = 1 || sentences = 2) $"{row.Id}: {sentences} sentences"
                      Expect.equal (slots told) (slots row.Text) $"{row.Id}: its place"

                      Expect.isFalse
                          (Regex.IsMatch(told, @"\b(the party|heroes|you|is|are|has)\b"))
                          $"{row.Id}: past, no hero"

              for kind in
                  [ MetKind.Traveller
                    MetKind.News
                    MetKind.Need
                    MetKind.Sight
                    MetKind.Find
                    MetKind.Weather
                    MetKind.Threat ] do
                  Expect.isGreaterThanOrEqual (met |> List.filter (fun row -> row.Kind = kind)).Length 10 $"{kind}"

              // Those that a page can tell (#461): a story should not come to the end of a kind.
              for kind in [ MetKind.Traveller; MetKind.News; MetKind.Need; MetKind.Sight; MetKind.Find ] do
                  let told = met |> List.filter (fun row -> row.Kind = kind && row.Ends.IsEmpty && row.Needs.IsEmpty)

                  Expect.isGreaterThanOrEqual told.Length 25 $"{kind}"

              Expect.isGreaterThanOrEqual (met |> List.filter _.Ride).Length 5 "rides"
          }

          test "the camp: a person where one comes, and nobody else named" {
              for row in seeds do
                  let expected =
                      match row.Kind with
                      | CampKind.Visitor
                      | CampKind.Companion -> 1
                      | CampKind.Dream
                      | CampKind.Sign -> 0

                  Expect.equal (slots row.Text).Length expected row.Text
                  Expect.isTrue (isSentence row.Text || row.Text.StartsWith "{person}") row.Text
          }

          test "rumours: as many true as half true and false" {
              for truth in [ Truth.True; Truth.Half; Truth.False ] do
                  Expect.isGreaterThanOrEqual
                      (rumours |> List.filter (fun row -> row.Truth = truth)).Length
                      24
                      $"{truth}"

              none (rumours |> List.filter (_.Really >> isSentence >> not)) "what is so"
          }

          test "things: a nature that fills a slot, and gear that the rules know and a hero can lift" {
              none (things |> List.filter (fun row -> not (Regex.IsMatch(row.Nature, "^an? ")))) "nature"
              none (things |> List.filter (_.Past >> isSentence >> not)) "past"

              let light =
                  [ "leather-armor"; "padded-armor"; "studded-leather-armor"; "hide-armor"; "chain-shirt"; "shield" ]

              for row in things do
                  match row.Kind with
                  | ThingKind.Gear key ->
                      Expect.isTrue ((Srd.tryWeapon key).IsSome || (Srd.tryArmor key).IsSome) key
                      Expect.isTrue ((Srd.tryArmor key).IsNone || List.contains key light) key
                  | ThingKind.Plain
                  | ThingKind.Treasure -> ()
          }

          test "names: enough in each sound that two stories seldom share one" {
              Expect.equal PeopleNames.families.Length 8 "sounds"

              for family in PeopleNames.families do
                  let all = names family
                  Expect.isGreaterThanOrEqual all.Length 450 family.Key
                  Expect.equal (List.distinct all).Length all.Length $"{family.Key}: a name made in two ways"
                  Expect.isTrue (all |> List.forall (fun name -> Regex.IsMatch(name, "^[A-Z][a-z]{2,9}$"))) family.Key

                  let made =
                      Set.ofList
                          [ for start in family.Starts do
                                for ending in family.Ends -> start + ending ]

                  none (family.Struck |> List.filter (made.Contains >> not)) $"{family.Key}: struck, never made"
          }

          test "regions: each keeps the rules, in plain words and with no proper name" {
              let regions = Regions.regions
              Expect.equal (regions |> List.distinctBy _.Id).Length regions.Length "ids"

              for region in regions do
                  none (Atlas.faults region) region.Id
                  Expect.isNone region.World $"{region.Id}: ours"

                  let below = region.Places |> List.filter (fun place -> place.Part = Part.Below)
                  Expect.isGreaterThanOrEqual below.Length 2 $"{region.Id}: places below"

                  for name in region.Name :: (region.Places |> List.map _.Name) do
                      Expect.equal name (name.ToLowerInvariant()) $"{region.Id}: a kind of place, not a name"
                      Expect.isLessThanOrEqual (words name) 4 name

                  let sentences =
                      [ region.Land
                        for place in region.Places do
                            place.See
                            place.Ask
                        yield! region.Ways |> List.map _.Text
                        yield! region.Ways |> List.choose _.Shut
                        yield! Option.toList region.BelowShut
                        yield! region.Dangers |> List.map _.Text ]

                  none (sentences |> List.filter (isSentence >> not)) $"{region.Id}: sentences"
                  none (region.Tone :: sentences |> List.filter unwanted.IsMatch) $"{region.Id}: a word we do without"
                  none (region.Tone :: sentences |> List.filter (slots >> List.isEmpty >> not)) $"{region.Id}: slots"
                  none (region.Ways |> List.filter _.To.IsSome) $"{region.Id}: leads to a row"

              let places = regions |> List.collect _.Places |> List.map _.Name
              Expect.equal (List.distinct places).Length places.Length "a place is in one region"
          }

          test "openings: each is a scene with a way out, in plain words and with no proper name" {
              let openings = Openings.openings
              Expect.equal (openings |> List.distinctBy _.Id).Length openings.Length "ids"
              Expect.equal (openings |> List.distinctBy _.Place).Length openings.Length "places"

              for opening in openings do
                  Expect.equal
                      opening.Place
                      (opening.Place.ToLowerInvariant())
                      $"{opening.Id}: a kind of place, not a name"

                  Expect.isLessThanOrEqual (words opening.Place) 4 opening.Place

                  let sentences = [ opening.Happens; opening.Ends; opening.Leads ]
                  none (sentences |> List.filter (isSentence >> not)) $"{opening.Id}: sentences"
                  none (sentences |> List.filter unwanted.IsMatch) $"{opening.Id}: a word we do without"
                  none (sentences |> List.filter (slots >> List.isEmpty >> not)) $"{opening.Id}: slots"
                  none (sentences |> List.filter (words >> (<) 40)) $"{opening.Id}: too long"

              let anywhere (setting: Setting) =
                  openings |> List.filter (fun opening -> suits opening.Settings (set [ setting ]))

              for setting in
                  [ Setting.City; Setting.Coast; Setting.Farm; Setting.Mountain; Setting.Water; Setting.Wild ] do
                  Expect.isGreaterThanOrEqual (anywhere setting).Length 5 $"enough openings for {setting}"
          }

          test "shut ways: a place, what is in the way and more than one honest way past, in plain words (#459)" {
              let rows = ShutWays.shutWays
              Expect.equal (rows |> List.distinctBy _.Id).Length rows.Length "ids"
              none (rows |> List.filter (fun row -> not (Regex.IsMatch(row.Id, "^[a-z]+(-[a-z]+){1,2}$")))) "id's form"

              // Both are made as places of a story, where nothing else may have the name.
              let names = rows |> List.collect (fun row -> [ row.Place; row.Beyond ])

              let others = (places |> List.map _.Name) @ (Regions.regions |> List.collect _.Places |> List.map _.Name)

              Expect.equal (List.distinct names).Length names.Length "a place is in one row"

              none
                  (names |> List.filter (fun name -> others |> List.exists (Slug.samePlace name)))
                  "nor in another table"

              for row in rows do
                  for name in [ row.Place; row.Beyond ] do
                      Expect.equal name (name.ToLowerInvariant()) $"{row.Id}: a kind of place, not a name"
                      Expect.isLessThanOrEqual (words name) 5 name

                  let sentences = [ row.See; row.Note; row.BeyondSee; row.Past; yield! row.Clues ]
                  let acts = (row.Ways |> List.map _.Text) @ row.Vain
                  let texts = row.Effect :: row.Find :: sentences @ acts

                  none (sentences |> List.filter (isSentence >> not)) $"{row.Id}: sentences"
                  none (texts |> List.filter unwanted.IsMatch) $"{row.Id}: a word we do without"
                  none (texts |> List.filter (slots >> List.isEmpty >> not)) $"{row.Id}: slots"
                  Expect.isLessThanOrEqual (words row.See) 45 $"{row.Id}: see"
                  Expect.isLessThanOrEqual (words row.Note) 120 $"{row.Id}: note"

                  none
                      (row.BeyondSee :: row.Past :: row.Clues @ acts |> List.filter (words >> (<) 30))
                      $"{row.Id}: too long"

                  Expect.isTrue (Regex.IsMatch(row.Find, "^an? ")) $"{row.Id}: a find that fills a slot"

                  // A state that opens the way, whoever brings it about: no way past is named in it.
                  Expect.stringStarts row.Effect "the party can " row.Id
                  Expect.equal row.Clues.Length 2 $"{row.Id}: clues"
                  Expect.isGreaterThanOrEqual row.Ways.Length 3 $"{row.Id}: ways"

                  Expect.equal
                      (row.Ways |> List.distinctBy _.Deed).Length
                      row.Ways.Length
                      $"{row.Id}: each another deed"

                  Expect.exists row.Ways _.Gear.IsEmpty $"{row.Id}: a way with bare hands"
                  Expect.equal row.Vain.Length 2 $"{row.Id}: tries in vain"

                  for act in acts do
                      Expect.isTrue
                          (System.Char.IsLower act[0] && not (act.EndsWith '.'))
                          $"{row.Id}: reads on from a name"

                      Expect.isFalse (Regex.IsMatch(act, @"\b(she|he|her|his|him)\b")) $"{row.Id}: whoever does it"

                  // What a clue shows is how the thing works: it never tells what to do.
                  for clue in row.Clues do
                      none
                          (row.Ways |> List.filter (fun way -> overlap (stems clue) (stems way.Text) > 0.35))
                          $"{row.Id}: a clue that gives a way"

              none (rows |> List.map (fun row -> $"{row.See} {row.BeyondSee}") |> alike) "two alike"

              for setting in settings do
                  Expect.isGreaterThanOrEqual
                      (rows |> List.filter (fun row -> suits row.Settings (set [ setting ]))).Length
                      2
                      $"{setting}"

              for deed in rows |> List.collect _.Ways |> List.countBy _.Deed do
                  Expect.isLessThanOrEqual (snd deed) (rows.Length * 2 / 3) $"{fst deed}: not the answer everywhere"
          }

          test "a region with too few places that are not safe is refused" {
              let region = List.head Regions.regions

              let tame =
                  { region with
                      Places = region.Places |> List.map (fun place -> { place with Safe = true }) }

              Expect.contains
                  (Atlas.faults tame)
                  "it needs at least 3 places that are not safe"
                  "one of them holds the big event"
          }

          test "a region's ties are plain, very different, and refused when they do not hold" {
              let tied =
                  Regions.regions |> List.choose (fun region -> region.Ties |> Option.map (fun ties -> region, ties))

              Expect.equal tied.Length Regions.regions.Length "every region of ours has ties"

              for region, ties in tied do
                  for trouble in ties.Troubles do
                      Expect.equal
                          trouble.Who[0]
                          (System.Char.ToLowerInvariant trouble.Who[0])
                          "a kind of person, not a name"

                      Expect.stringStarts trouble.Wants "to " $"{region.Id}: a wish"
                      Expect.isFalse (unwanted.IsMatch trouble.Wants) trouble.Wants

              for aim in
                  [ AimKind.FindSomebody
                    AimKind.GetThing
                    AimKind.StopThing
                    AimKind.GetOut
                    AimKind.WinOver
                    AimKind.FindOut ] do
                  Expect.exists tied (fun (_, ties) -> List.contains aim ties.Aims) $"a region for {aim}"

              let region, ties = tied.Head

              let faultsOf changed = Atlas.faults { region with Ties = Some changed }
              Expect.isEmpty (faultsOf ties) "as written"
              Expect.isNonEmpty (faultsOf { ties with Never = ties.Has }) "a nature that it has"
              Expect.isNonEmpty (faultsOf { ties with Uses = [] }) "no place does anything"

              let slotless = ties.Troubles |> List.map (fun trouble -> { trouble with Wants = "to rest" })
              Expect.isNonEmpty (faultsOf { ties with Troubles = slotless }) "no slot"
          }

          test "a row fits a place by its settings, and a world by its needs" {
              Expect.isTrue (suits [] (set [ Setting.Under ])) "empty is anywhere"
              Expect.isTrue (suits [ Setting.City; Setting.Under ] (set [ Setting.Under ])) "one of them"
              Expect.isFalse (suits [ Setting.City ] (set [ Setting.Under; Setting.Wild ])) "none of them"
              Expect.isTrue (allowed [] Set.empty) "needs nothing"
              Expect.isFalse (allowed [ Need.Magic ] (set [ Need.Gods ])) "no magic here"
          } ]
