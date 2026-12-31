/// A place that the player names and the story has never told of (#502, docs/design/where-we-are.md): "the airship dock", "the
/// nearest inn". Without a word for it the plan put the nearest known place in its stead. Code finds such a name; one closed
/// question says what it is; and the writers are told, so that the party gets there or hears that there is no such place.
module RPGGen.Core.Sought

open System.Text.RegularExpressions

type Sought =
    /// Such a place may well be near: it is made, and they go there.
    | MayBeNear of name: string
    /// Such a place cannot be here: the party stays, and the page says so.
    | NotHere of name: string

/// SAME: known already, by another name, or in view where they stand. NEW: it may well be near. NO: it cannot be here.
let words = [ "SAME"; "NEW"; "NO" ]

/// The words of a text that may name something, without their endings: "the goatherd's huts" is goatherd and hut.
let private stems (text: string) =
    Regex.Matches(text.ToLowerInvariant().Replace('’', '\''), "[a-z][a-z']*")
    |> Seq.map (fun found -> Regex.Replace(found.Value, "'s?$", ""))
    |> Seq.map (fun word -> if word.Length > 4 then word.TrimEnd 's' else word)
    |> Seq.filter (fun word -> word.Length > 2 && word <> "the")
    |> Set.ofSeq

/// Every word that the players have read, and every name that the story has.
let private told (pages: Page list) (world: World) =
    [ for page in pages do
          page.Narration
          page.Input
      for place in world.Locations.Values do
          $"{place.Name} {place.Description} {place.Visual}"
          yield! place.Exits |> List.map _.Label
      for person in world.Characters.Values do
          person.Name
      for quest in world.Quests.Values do
          $"{quest.Title} {quest.Goal}"
      for region in world.Regions do
          region.Name
      world.Bible.Title
      world.Bible.Genre ]
    |> List.map stems
    |> Set.unionMany

/// The world with the places that the players know, and no other: those that a page has told of, and those that the map draws, as
/// their names can be read there. What the story holds beyond them is no known place in a question.
let known (pages: Page list) (world: World) : World =
    let seen = PlayersView.seenOnMap pages world

    let players = PlayersView.world pages world

    { players with
        Locations = players.Locations |> Map.filter (fun place _ -> not (seen.Unknown.Contains place)) }

/// Is the name that of a place which the story holds and the players do not know? Then it is not made a second time, nor given
/// away: it is not here, as they have not heard of it.
let isUndiscovered (pages: Page list) (world: World) (name: string) : bool =
    let asked = stems name

    (PlayersView.seenOnMap pages world).Unknown
    |> Seq.choose world.Locations.TryFind
    |> Seq.map (_.Name >> stems)
    |> Seq.exists (fun own -> not own.IsEmpty && Set.isSubset own asked)

/// What a name says that the place is: "tower", of "the ruined tower".
let private kind (name: string) = Regex.Match(name.ToLowerInvariant(), @"[a-z'’]+\W*$").Value |> stems

/// The last thing that the pages before the last one told of such a place: "a broken tower", for "the ruined tower".
let toldBefore (pages: Page list) (name: string) : string option =
    let last = kind name

    let sentences (page: Page) = Regex.Split(page.Narration, @"(?<=[.!?])\s+") |> List.ofArray

    match List.rev pages with
    | _ :: earlier when not last.IsEmpty ->
        earlier |> List.tryPick (sentences >> List.tryFindBack (stems >> Set.isSubset last))
    | _ -> None

/// `world`: with the places that the players know (`known`). The place that the words set out for, when one of its words stands nowhere in the story so far.
let find (pages: Page list) (world: World) (input: string) : string option =
    PartyMove.unknownNamed world input
    |> Option.filter (fun name -> not (Set.isSubset (stems name) (told pages world)))

/// What the answers say. Any doubt whether it is a new place at all: None, and the page is played as it was. Between the other
/// two a doubt makes the place, so that nobody is refused a place that could be there.
let read (name: string) (odds: Map<string, float> option list) : Sought option =
    Odds.sharesInEveryOrder words odds
    |> Option.filter (List.forall (fun order -> order "SAME" < 0.5))
    |> Option.map (fun orders ->
        if orders |> List.forall (fun order -> order "NO" >= 0.5) then NotHere name else MayBeNear name)

/// The player is told in plain words that the place is not there, when the page's text does not name it.
let leftOut (text: string) (sought: Sought option) : string list =
    match sought with
    | Some(NotHere name) when kind name |> Set.isEmpty || not (Set.isSubset (kind name) (stems text)) ->
        [ $"There is no such place as {name} here, and nobody here knows of one." ]
    | _ -> []
