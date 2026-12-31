/// Events in the night (#338, docs/design/night-events.md): the arc writer's request for an act's, and the Resolver's note
/// on the page that tells one. No example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.NightPrompts

open RPGGen.Core

/// The arc writer's request: `afters` and `people` are the words it may pick (Night.afters, Night.people).
let nightsUser (world: World) (pages: Page list) (arc: Arc) (act: Act) (afters: string list) (people: CastEntry list) =
    Slice.planState world pages
    <| String.concat
        "\n"
        [ yield ""
          yield "THE STORY'S SHAPE:"
          yield ArcPrompts.arcText arc
          yield ""
          yield
              $"WRITE NOW: one or two events for act {act.Number} that come while the party sleeps, at a camp or an inn. Each waits until the party has done something first, however long that takes, and comes because of it. The party may never have it, so nothing in the story may need it."
          yield "- After: what the party has done first, word for word from this list:"
          yield! afters |> List.map (fun after -> $"  - {after}")
          yield
              "- Kind: Person for somebody who comes to where they sleep, or for one of the party who has something to tell; Dream for a dream; Sign for something to be seen or heard where they sleep, or news of what they did."
          yield "- Who: for a Person, the one who comes or speaks, from this list. For a Dream or a Sign, nobody."
          if people.IsEmpty then
              yield "  - nobody can come in this act: write a Dream or a Sign"
          yield! people |> List.map (fun entry -> $"  - {entry.Name}")
          yield
              "- Moment: InTheNight if it wakes them in the dark; OnWaking if it is there when they wake. A Dream is InTheNight."
          yield
              "- What: one or two sentences saying what happens or what is there, and why it comes now. It opens something that the party can answer or leave alone. It may say what the world makes someone feel, in body or mood, but never what the party does, says, thinks or decides. Nobody attacks, nothing is taken from the party, and nobody leaves the party. A Dream shows; it never tells a truth outright. Do not give away the act's turning point or the ending." ]

/// The Resolver's note on the page of a night on which foes come upon the camp (`Raid`).
let private raidNote (world: World) =
    let foes = Encounter.foesAt world world.PartyLocation

    let named =
        foes
        |> List.map (fun foe -> $"{foe.Name} [{Id.character foe.Id}], {foe.Description}")
        |> Names.joinAnd

    let asks =
        if foes |> List.exists (fun foe -> Srd.talks foe.StatBlock) then
            " One of them says aloud what they want from the party: something the party can do or refuse."
        else
            ""

    String.concat
        "\n"
        [ "\n\nTHIS NIGHT foes come upon the camp:"
          $"The party's sleep is broken in the dark, hours before morning, by {named}. They are there already: no op brings them."
          $"In the beat, first what the party did before they slept, with no hint of what is coming; then the sleep; then what wakes them, and the foes themselves, named, seen plainly but still some way off, coming on and about to attack.{asks} No blow lands on this page, and nobody is hurt. Stop there. The party answers on the next page: do not say what they do, say or decide about it. They are rested already. It is still night when the page ends." ]

/// The Resolver's note on the page of a rest that tells an event, or on which foes come; "" on any other.
let resolverNote (world: World) (events: Event list) =
    match Night.told world events with
    | None when events |> List.exists _.IsCampRaided -> raidNote world
    | None -> ""
    | Some night ->
        let when' =
            match night.Moment with
            | InTheNight ->
                "The party's sleep is broken in the dark, hours before morning. It is still night when the page ends."
            | OnWaking -> "The party has slept its fill, whatever the hour is now. It is there as they wake."

        let who =
            match night.Kind with
            | Comes key ->
                world.Arc
                |> Option.bind (StoryArc.tryCast key)
                |> Option.bind (fun entry -> StoryArc.entityOf entry |> Option.orElse (StoryArc.namesake world entry))
                |> Option.bind (function
                    | Character id ->
                        Some $" {Slice.name world id} [{Id.character id}] is there already: no op brings them."
                    | _ -> None)
                |> Option.defaultValue ""
            | Dream ->
                " It is a dream one of the party has, told plainly as a dream. Nothing in it is real, so no op records it. The page ends as the dreamer wakes in the dark."
            | Sign -> ""

        String.concat
            "\n"
            [ "\n\nTHIS NIGHT (your own plan, hidden from the players until this page tells it):"
              $"{when'} What comes: {night.What}{who}"
              "In the beat, first what the party did before they slept, with no hint of what is coming; then the sleep; then this, plainly, in front of them. Stop there. The party answers on the next page: do not say what they do, say or decide about it. They are rested already, whatever comes." ]
