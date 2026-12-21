/// The web of links (#226): who knows what, false beliefs, and the graph's queries.
module RPGGen.Core.Tests.GraphTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private person name = Node.Entity(Character(CharacterId name))
let private guild = Node.Faction(FactionId "the-quiet-hand")
let private cave = Node.Entity(Location(LocationId "ledge-cave"))
let private secret = Node.Secret(BeatKey "a1")

let private link from kind toward : Link =
    { From = from
      Kind = kind
      To = toward }

let private tam = CharacterId "old-tam"
let private hilde = CharacterId "hilde"
let private oriel = CharacterId "oriel"
let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private beat: Beat =
    { Key = BeatKey "a1"
      Act = 1
      What = "the ledger is found"
      Lead = "the guild sank the ferry"
      Turn = false
      Needs = []
      Routes = []
      Opened = None
      Pushed = None
      Reached = None
      Lost = None }

let private arc: Arc =
    { Throughline = ""
      Ending = ""
      Opening =
        { Place = CastKey "c1"
          Situation = ""
          Present = [] }
      Acts = []
      Beats = [ beat ]
      Cast = []
      Closed = None }

let private blankPage: Page =
    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private after (world: World) requests =
    requests
    |> List.fold
        (fun current request -> Evolve.fold current (Expect.wantOk (Links.change current request) $"%A{request}"))
        world

/// The fixture with Hilde and Oriel here, an arc with one beat and a guild.
let private start, private startEvents =
    let peopled, made = apply world [ npc "Hilde" None; npc "Oriel" None ]
    let founded = Expect.wantOk (Links.change peopled (Links.Request.Found "The Quiet Hand")) "a guild"
    let later = ArcDrafted arc :: founded
    Evolve.fold peopled later, setupEvents @ made @ later

let private refused (world: World) request (why: string) =
    let problems = Expect.wantError (Links.change world request) why
    Expect.isNonEmpty problems why

let private thief = link (person "oriel") LinkKind.MemberOf guild
let private honest = link (person "oriel") LinkKind.Serves (person "old-tam")
let private npcOf = Knower.Npc

// ---------- Generated requests ----------

let private people = [ "mira"; "bram"; "old-tam"; "hilde"; "oriel"; "ghost" ]

let private kinds =
    [ LinkKind.FriendlyTo
      LinkKind.HostileTo
      LinkKind.ParentOf
      LinkKind.SiblingOf
      LinkKind.SpouseOf
      LinkKind.RelativeOf
      LinkKind.Serves
      LinkKind.MemberOf
      LinkKind.Leads
      LinkKind.BasedAt
      LinkKind.Concerns ]

let private genRequest: Gen<Links.Request> =
    let anyone = Gen.elements people |> Gen.map CharacterId
    // Few of them, so that links meet: rivals, lies about what holds, and old news.
    let node = Gen.elements ((people |> List.map person) @ [ guild; guild; secret; cave ])
    let anyLink = Gen.map3 link node (Gen.elements kinds) node
    let some = Gen.choose (0, 3) |> Gen.bind (fun count -> Gen.listOfLength count anyone)

    Gen.oneof
        [ Gen.map2 (fun made openly -> Links.Request.Make(made, openly)) anyLink some
          Gen.map Links.Request.End anyLink
          Gen.map4
              (fun told by hearers overheard -> Links.Request.Tell(told, by, hearers, overheard))
              anyLink
              anyone
              some
              some
          Gen.map2 (fun who found -> Links.Request.FindOut(who, found)) anyone anyLink
          Gen.elements [ "The Quiet Hand"; "Salt Watch"; "Hilde"; "" ] |> Gen.map Links.Request.Found ]

type RequestsArb =
    static member Requests() =
        Gen.choose (1, 120) |> Gen.bind (fun count -> Gen.listOfLength count genRequest) |> Arb.fromGen

let private config =
    { FsCheckConfig.defaultConfig with
        arbitrary = [ typeof<RequestsArb> ]
        maxTest = 300 }

/// Every world on the way, the events made and how many requests were accepted.
let private play (requests: Links.Request list) =
    requests
    |> List.fold
        (fun (worlds, events, accepted) request ->
            match Links.change (List.head worlds) request with
            | Ok made -> Evolve.fold (List.head worlds) made :: worlds, events @ made, accepted + 1
            | Error _ -> worlds, events, accepted)
        ([ start ], [], 0)

/// How far apart nodes are, worked out another way: relax every link until nothing gets nearer.
let private distances (from: Node) (links: Link list) =
    let relax (known: Map<Node, int>) =
        links
        |> List.collect (fun joined -> [ joined.From, joined.To; joined.To, joined.From ])
        |> List.fold
            (fun (sofar: Map<Node, int>) (near, far) ->
                match sofar.TryFind near, sofar.TryFind far with
                | Some steps, None -> sofar.Add(far, steps + 1)
                | Some steps, Some held when steps + 1 < held -> sofar.Add(far, steps + 1)
                | _ -> sofar)
            known

    Seq.init (links.Length + 1) ignore |> Seq.fold (fun known () -> relax known) (Map [ from, 0 ])

[<Tests>]
let tests =
    testList
        "graph"
        [ test "a thief hides what he is, lies, and is found out (Ryan's example)" {
              let made = after start [ Links.Request.Make(thief, []) ]
              Expect.equal (Graph.believedBy (npcOf oriel) made) [ thief ] "he knows what he is"
              Expect.isEmpty (Graph.believedBy Knower.Party made) "the party does not"
              Expect.equal (Graph.secretFrom (npcOf oriel) Knower.Party made) [ thief ] "he knows they do not"

              let lied = after made [ Links.Request.Tell(honest, oriel, [ mira; bram ], []) ]
              Expect.equal (Graph.believedBy Knower.Party lied) [ honest ] "the party believes the lie"
              Expect.equal (Graph.mistakesOf Knower.Party lied) [ honest ] "it is false"
              Expect.equal (Graph.believedBy (npcOf oriel) lied) [ thief ] "the liar does not believe it"
              Expect.equal (Graph.supposedOf (npcOf oriel) Knower.Party lied) [ honest ] "he thinks they do"
              Expect.equal (Graph.supposedOf Knower.Party (npcOf oriel) lied) [ honest ] "they think he means it"
              Expect.equal (Graph.truth lied) [ thief ] "a lie changes nothing that is true"

              let caught = after lied [ Links.Request.FindOut(mira, honest); Links.Request.FindOut(bram, thief) ]

              Expect.equal (Graph.believedBy Knower.Party caught) [ thief ] "one member finds out for the party"
              Expect.isEmpty (Graph.mistakesOf Knower.Party caught) "no longer fooled"

              Expect.equal
                  (Graph.secretFrom (npcOf oriel) Knower.Party caught)
                  [ thief ]
                  "he still thinks they do not know, wrongly"
          }

          test "someone who overhears knows, and nobody knows they do" {
              let heard =
                  after start [ Links.Request.Make(thief, []); Links.Request.Tell(thief, oriel, [ tam ], [ hilde ]) ]

              Expect.equal (Graph.believedBy (npcOf hilde) heard) [ thief ] "she heard it"
              Expect.equal (Graph.supposedOf (npcOf hilde) (npcOf tam) heard) [ thief ] "she knows Tam knows"
              Expect.isEmpty (Graph.supposedOf (npcOf tam) (npcOf hilde) heard) "Tam does not know she does"
              Expect.isEmpty (Graph.supposedOf (npcOf oriel) (npcOf hilde) heard) "nor does Oriel"
          }

          test "a link made openly is known to be shared; one that ends is old news to whoever is not told" {
              let shared = after start [ Links.Request.Make(thief, [ tam ]) ]
              Expect.equal (Graph.supposedOf (npcOf oriel) (npcOf tam) shared) [ thief ] "Oriel knows Tam knows"
              let ended = after shared [ Links.Request.End thief ]
              Expect.isEmpty (Graph.truth ended) "it ended"
              Expect.isEmpty (Graph.believedBy (npcOf oriel) ended) "he knows"
              Expect.equal (Graph.mistakesOf (npcOf tam) ended) [ thief ] "Tam does not"
              let again = after ended [ Links.Request.Make(thief, []) ]
              Expect.equal again.Links.Length 1 "one record, made again"
              Expect.isEmpty (Graph.mistakesOf (npcOf tam) again) "and he is right again"
          }

          test "a new feeling or kinship replaces its rival, in the world and in the minds of those told" {
              let warm = link (person "hilde") LinkKind.FriendlyTo (person "old-tam")
              let cold = { warm with Kind = LinkKind.HostileTo }

              let turned = after start [ Links.Request.Make(warm, [ tam ]); Links.Request.Make(cold, []) ]

              Expect.equal (Graph.truth turned) [ cold ] "one feeling at a time"
              Expect.equal (Graph.believedBy (npcOf hilde) turned) [ cold ] "hers"
              Expect.equal (Graph.believedBy (npcOf tam) turned) [ warm ] "Tam still thinks she likes him"
              let told = after turned [ Links.Request.Tell(cold, hilde, [ tam ], []) ]
              Expect.equal (Graph.believedBy (npcOf tam) told) [ cold ] "until she says so"
              Expect.equal (Graph.supposedOf (npcOf hilde) (npcOf tam) told) [ cold ] "and she knows he knows"

              let parent = link (person "old-tam") LinkKind.ParentOf (person "hilde")
              let child = link (person "hilde") LinkKind.ParentOf (person "old-tam")
              let kin = after start [ Links.Request.Make(parent, []); Links.Request.Make(child, []) ]
              Expect.equal (Graph.truth kin) [ child ] "a pair has one kinship, whichever way round"
              Expect.isEmpty (Graph.believedBy (npcOf hilde) kin) "kinship may be known to nobody"
          }

          test "nobody can be told what they feel or whom they serve" {
              let warm = link (person "hilde") LinkKind.FriendlyTo (person "old-tam")
              let cold = { warm with Kind = LinkKind.HostileTo }

              let told =
                  after start [ Links.Request.Make(warm, [ tam ]); Links.Request.Tell(cold, oriel, [ hilde; tam ], []) ]

              Expect.equal (Graph.believedBy (npcOf hilde) told) [ warm ] "she knows her own mind"
              Expect.equal (Graph.believedBy (npcOf tam) told) [ cold ] "Tam is fooled"
              Expect.equal (Graph.supposedOf (npcOf hilde) (npcOf tam) told) [ cold ] "and she heard him be told"
              let member' = link (person "mira") LinkKind.MemberOf guild
              let accused = after start [ Links.Request.Tell(member', oriel, [ mira; tam ], []) ]
              Expect.isEmpty (Graph.believedBy Knower.Party accused) "nor can the party"
              Expect.equal (Graph.mistakesOf (npcOf tam) accused) [ member' ] "Tam believes it"
          }

          test "a mutual link is the same both ways round" {
              let one = link (person "old-tam") LinkKind.SiblingOf (person "hilde")
              let other = link (person "hilde") LinkKind.SiblingOf (person "old-tam")
              let made = after start [ Links.Request.Make(one, []) ]
              refused made (Links.Request.Make(other, [])) "it holds already"
              Expect.equal (after made [ Links.Request.End other ] |> Graph.truth) [] "either way names it"
          }

          test "requests that cannot be are refused" {
              let make made = Links.Request.Make(made, [])
              refused start (make (link (person "ghost") LinkKind.MemberOf guild)) "nobody"

              refused
                  start
                  (make (
                      { thief with
                          To = Node.Faction(FactionId "x") }
                  ))
                  "no faction"

              refused start (make (link (Node.Secret(BeatKey "z9")) LinkKind.Concerns guild)) "no secret"
              refused start (make (link (person "oriel") LinkKind.Serves (person "oriel"))) "himself"
              refused start (make (link (person "oriel") LinkKind.MemberOf (person "hilde"))) "not a faction"
              refused start (make (link guild LinkKind.Serves (person "hilde"))) "a faction serves nobody"
              refused start (make (link (person "oriel") LinkKind.Concerns guild)) "only a secret concerns"
              refused start (make (link cave LinkKind.BasedAt guild)) "a place is based nowhere"
              refused start (make (link (person "mira") LinkKind.HostileTo (person "oriel"))) "the player's choice"
              refused start (make (link (person "oriel") LinkKind.HostileTo (person "mira"))) "that is Attitude"
              refused start (Links.Request.End thief) "it never held"
              refused start (Links.Request.Found "the quiet hand") "the guild exists"
              refused start (Links.Request.Found " ") "no name"
              refused start (Links.Request.FindOut(hilde, thief)) "nothing to find out"
              refused start (Links.Request.Tell(thief, mira, [ bram ], [])) "the party already shares all it knows"
          }

          test "telling needs people who can hear each other" {
              let tell = Links.Request.Tell(thief, oriel, [ hilde ], [])
              let away, _ = apply start [ MoveCharacter(hilde, Place "ledge-cave") ]
              refused away tell "she is elsewhere"
              refused (Evolve.fold start [ LifeChanged(hilde, Dead) ]) tell "she is dead"
              refused (after start [ tell ]) tell "she knows"
          }

          test "a faction's id is not taken again" {
              let after, _ = apply start [ npc "The Quiet Hand" None ]
              Expect.isTrue (after.Characters.ContainsKey(CharacterId "the-quiet-hand-2")) "the person gets the next id"
              Expect.isEmpty (Invariants.check start after) ""
          }

          test "within and path walk links both ways, over the view they are given" {
              let serves = link (person "hilde") LinkKind.Serves (person "old-tam")
              let about = link secret LinkKind.Concerns guild

              let web =
                  after
                      start
                      [ Links.Request.Make(thief, [])
                        Links.Request.Make(about, [])
                        Links.Request.Make(honest, [])
                        Links.Request.Make(serves, [ mira ]) ]

              Expect.equal
                  (Graph.within 2 guild (Graph.truth web))
                  [ guild, 0; person "oriel", 1; secret, 1; person "old-tam", 2 ]
                  "two links around the guild"

              Expect.equal
                  (Graph.path secret (person "hilde") (Graph.truth web))
                  (Some [ about; thief; honest; serves ])
                  "from the secret to Hilde"

              Expect.isNone (Graph.path secret (person "hilde") (Graph.believedBy Knower.Party web)) "not known"
              Expect.equal (Graph.path guild guild []) (Some []) "nowhere to go"

              Expect.equal
                  (Graph.touching (person "hilde") (Graph.believedBy Knower.Party web))
                  [ serves ]
                  "what the party knows about Hilde"
          }

          test "the generator makes accepted and refused requests, lies and rivals" {
              let runs = RequestsArb.Requests().Generator |> Gen.sample 100
              let played = runs |> Array.map play
              let asked = runs |> Array.sumBy List.length
              let accepted = played |> Array.sumBy (fun (_, _, count) -> count)
              Expect.isGreaterThan (float accepted / float asked) 0.05 $"{accepted}/{asked}"
              let last = played |> Array.map (fun (worlds, _, _) -> List.head worlds)
              let knowers = Knower.Party :: ([ tam; hilde; oriel ] |> List.map npcOf)

              Expect.exists
                  last
                  (fun world -> knowers |> List.exists (fun who -> not (Graph.mistakesOf who world).IsEmpty))
                  "someone is fooled"

              Expect.exists
                  last
                  (fun world ->
                      List.allPairs world.Links world.Links
                      |> List.exists (fun (first, second) -> Links.rivals first.Link second.Link))
                  "rivals meet"
          }

          testPropertyWithConfig config "invariants hold after every request" (fun (requests: Links.Request list) ->
              let worlds, _, _ = play requests

              for after in worlds do
                  Expect.isEmpty (Invariants.check start after) $"%A{after.Links}")

          testPropertyWithConfig config "the web follows the log, a page at a time, and tear-out" (fun requests ->
              // Two pages, each request's events after the page's own (`Arced`), as the DM's step stores them.
              let first = requests |> List.take (requests.Length / 2)
              let halfWorlds, firstEvents, _ = play first
              let worlds, events, _ = play requests

              let page number own arced =
                  { blankPage with
                      Number = number
                      Events = own
                      Arced = arced }

              let pages =
                  [ page 0 startEvents None
                    page 1 [] (Some firstEvents)
                    page 2 [] (Some(events |> List.skip firstEvents.Length)) ]

              Expect.equal (Evolve.ofPages pages) (List.head worlds) "reloaded"
              Expect.equal (Evolve.ofPages (List.take 2 pages)) (List.head halfWorlds) "the last page torn out")

          testPropertyWithConfig
              config
              "only those a request names, or the link's own person, learn it"
              (fun requests ->
                  requests
                  |> List.fold
                      (fun before request ->
                          match Links.change before request with
                          | Error _ -> before
                          | Ok made ->
                              let now = Evolve.fold before made

                              let own (about: Link) =
                                  match about.From with
                                  | Node.Entity(Character id) -> [ id ]
                                  | _ -> []

                              let link, named =
                                  match request with
                                  | Links.Request.Found _ -> None, []
                                  | Links.Request.Make(link, openly) -> Some link, openly @ own link
                                  | Links.Request.End link -> Some link, []
                                  | Links.Request.Tell(link, _, hearers, overheard) -> Some link, hearers @ overheard
                                  | Links.Request.FindOut(who, link) -> Some link, [ who ]

                              let named = named |> List.map (Links.knower before) |> Set.ofList

                              for who in Knower.Party :: ([ tam; hilde; oriel ] |> List.map npcOf) do
                                  match Graph.believedBy who now |> List.except (Graph.believedBy who before) with
                                  | [] -> ()
                                  | learned ->
                                      Expect.equal
                                          learned
                                          (link |> Option.map Links.normal |> Option.toList)
                                          "that link"

                                      Expect.isTrue (named.Contains who) $"{who} learned it from %A{request}"

                              now)
                      start
                  |> ignore)

          testPropertyWithConfig config "within and path agree with distances worked out another way" (fun requests ->
              let worlds, _, _ = play requests
              // Every link anyone ever claimed: a denser web than the truth alone.
              let links = (List.head worlds).Links |> List.map _.Link
              let nodes = (people |> List.map person) @ [ guild; secret; cave ]

              for from in nodes do
                  let far = distances from links

                  for steps in 0..4 do
                      let near = far |> Map.filter (fun _ distance -> distance <= steps)
                      let found = Graph.within steps from links
                      Expect.equal (Map.ofList found) near "the same nodes, as far"
                      Expect.equal found.Length near.Count "each once"
                      Expect.equal (found |> List.map snd) (found |> List.map snd |> List.sort) "nearest first"

                  for goal in nodes do
                      match Graph.path from goal links with
                      | None -> Expect.isFalse (far.ContainsKey goal) "no way"
                      | Some walked ->
                          Expect.equal walked.Length far[goal] "a shortest way"

                          let arrived =
                              walked
                              |> List.fold
                                  (fun node (step: Link) ->
                                      Expect.isTrue (step.From = node || step.To = node) "each link joins the last"
                                      if step.From = node then step.To else step.From)
                                  from

                          Expect.equal arrived goal "it gets there") ]
