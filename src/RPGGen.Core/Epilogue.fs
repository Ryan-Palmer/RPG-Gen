/// The page after a book's last one, some months later (#581, docs/design/epilogue.md): the people the party met say what
/// became of them. Code picks at most three, with one fact each from the log. It writes nobody's ending: the page does.
module RPGGen.Core.Epilogue

/// How somebody is on the page.
type Part =
    /// They are where the party is.
    | Comes
    /// Too far off: their words come by letter or with somebody.
    | SendsWord
    /// Another speaks of them.
    | Died

type Told =
    {
        Who: Character
        Part: Part
        /// What the log knows of them and the party, and the players too.
        Fact: string
        /// What the book's contents say on the last pages that name them, oldest first.
        Pages: string list
    }

type Epilogue =
    { Place: LocationId; People: Told list }

let private mostPeople = 3

let private mostPages = 3

/// Somebody of whom the log has nothing but that they live is worth telling of when this many pages were about them.
let private leastPages = 2

/// What the reader asks for it with: the words on its button, and so on the page.
let asked = "Some months later"

let private days = 120

/// The hour the page is set at: early evening, when people have time to sit.
let private hour = 17

/// Whether the last of these pages is an epilogue.
let isTold (pages: Page list) = pages |> List.tryLast |> Option.exists (_.Events >> List.exists _.IsEpilogueTold)

/// The book itself.
let without (pages: Page list) = if isTold pages then List.truncate (pages.Length - 1) pages else pages

let private withStop (text: string) = text.Trim().TrimEnd('.') + "."

/// The jobs the party took from somebody, done before left undone.
let private jobsOf (world: World) (who: Character) =
    world.Hooks
    |> List.filter (fun hook -> hook.Holder = ContactPerson who.Id)
    |> List.choose (fun hook ->
        hook.Taken
        |> Option.bind (fst >> world.Quests.TryFind)
        |> Option.map (fun quest -> hook, quest.Status))
    |> List.sortBy (snd >> _.IsCompleted >> not)
    |> List.map (fun (hook, status) ->
        match status with
        | Completed _ -> 0, withStop $"The party did the job that {who.Name} asked of them: {hook.Goal}"
        | Failed _ -> 1, withStop $"The party took on a job for {who.Name} and it came to nothing: {hook.Goal}"
        | Active -> 1, withStop $"The party took on a job for {who.Name} and did not finish it: {hook.Goal}")

/// What the log has of somebody and the party, the weightiest first.
let private factsOf (world: World) (events: Event list) (who: Character) : (int * string) list =
    let promised (promise: Promise) =
        promise.Item
        |> Option.bind world.Items.TryFind
        |> Option.map _.Name
        |> Option.defaultValue (Gold.words promise.Amount)

    [ yield! jobsOf world who

      if who.Life = Dead then
          yield 1, $"{who.Name} is dead: they died in the story."

      for promise in world.Promises |> List.filter (fun promise -> promise.From = who.Id) do
          if List.contains (PromiseKept promise.Id) events then
              yield 2, withStop $"{who.Name} promised the party a reward and paid it, for this: {promise.For}"
          elif promise.Open then
              yield
                  4,
                  withStop
                      $"{who.Name} promised the party {promised promise}, and it was still owed when the story ended. It was for this: {promise.For}"

      if
          events
          |> List.exists (function
              | CompanionLeft(id, _, _) -> id = who.Id
              | _ -> false)
      then
          yield 2, $"{who.Name} travelled with the party for a while, and then left it."

      if
          who.Attitude = Friendly
          && events
             |> List.exists (function
                 | AttitudeChanged(id, Friendly) -> id = who.Id
                 | _ -> false)
      then
          yield 3, $"{who.Name} was no friend of the party at first, and became one." ]

/// Those worth telling of, the weightiest fact first and then who has been on the most pages: people with a name, whom the
/// players know, outside the party and no foe of it.
let private worthTelling (pages: Page list) (world: World) =
    let seen = PlayersView.seen pages "" world
    let events = pages |> List.collect Evolve.pageEvents

    world.Characters.Values
    |> Seq.toList
    |> List.filter (fun who ->
        not (List.contains who.Id world.Party)
        && who.Kind <> PlayerCharacter
        && who.Life <> Down
        && who.Attitude <> Hostile
        && Srd.talks who.StatBlock
        && Names.isNamedPerson who.Name
        && PlayersView.showsCharacter seen who.Id
        && not (PlayersView.namesHidden seen who.Name))
    |> List.choose (fun who ->
        let named = pages |> List.map _.Summary |> List.filter (PlayersView.named who.Name)

        let living =
            if who.Life = Alive && named.Length >= leastPages then [ 5, $"{who.Name} is alive." ] else []

        // Whoever no page has named is nobody the reader knows, whatever the log has of them.
        (if named.IsEmpty then [] else factsOf world events who @ living)
        |> List.sortBy fst
        |> List.tryFind (snd >> PlayersView.namesHidden seen >> not)
        |> Option.map (fun (weight, fact) -> weight, named, who, fact))
    |> List.sortBy (fun (weight, named, _, _) -> weight, -named.Length)
    |> List.map (fun (_, named, who, fact) -> who, fact, List.skip (max 0 (named.Length - mostPages)) named)

/// Where they meet: at the first one's home if that is a safe place where the party has been, else at the safe place where
/// the party was last, else where the first one is.
let private meetingPlace (pages: Page list) (world: World) (first: Character) =
    let isSafe place = world.Judged.TryFind place = Some true
    let visited = pages |> List.collect Evolve.pageEvents |> Evolve.visited

    let wasAt =
        pages
        |> List.rev
        |> List.collect (_.Events >> List.rev)
        |> List.choose (function
            | PartyMoved(place, _) -> Some place
            | StoryBegan(_, start) -> Some start
            | _ -> None)

    if visited.Contains first.Location && isSafe first.Location then
        first.Location
    else
        wasAt |> List.tryFind isSafe |> Option.defaultValue first.Location

/// The epilogue of a book that has just closed; None when nobody living is worth telling of, or it is told already. At most
/// one of its people is dead, and one of the living is there to speak.
let due (pages: Page list) : Epilogue option =
    let world = Evolve.ofPages pages

    if not (StoryArc.closed world) || World.partyDead world || isTold pages then
        None
    else
        let dead, living = worthTelling pages world |> List.partition (fun (who, _, _) -> who.Life = Dead)

        living
        |> List.tryHead
        |> Option.map (fun (first, _, _) ->
            let place = meetingPlace pages world first
            let dead = List.truncate 1 dead

            let told part (who, fact, named) =
                { Who = who
                  Part = part who
                  Fact = fact
                  Pages = named }

            { Place = place
              People =
                (living
                 |> List.truncate (mostPeople - dead.Length)
                 |> List.map (told (fun who -> if who = first || who.Location = place then Comes else SendsWord)))
                @ (dead |> List.map (told (fun _ -> Died))) })

/// What the log has of the months gone by: the time, and who is where.
let events (world: World) (epilogue: Epilogue) : Event list =
    let now = World.minutes world.Clock
    let until = (now / (24 * 60) + days) * 24 * 60 + hour * 60
    let passed = Clock.advanceTime world (until - now)

    let living = world.Party |> List.filter (fun id -> world.Characters[id].Life <> Dead)

    [ yield! passed
      if world.PartyLocation <> epilogue.Place then
          yield PartyMoved(epilogue.Place, living)
      for told in epilogue.People do
          if told.Part = Comes && told.Who.Location <> epilogue.Place then
              yield CharacterMoved(told.Who.Id, epilogue.Place)
      yield EpilogueTold(epilogue.People |> List.map _.Who.Id) ]
