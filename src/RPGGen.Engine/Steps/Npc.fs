/// The addressed person speaks for itself (#253, docs/design/npc-agents.md): a narrow call picks who must answer the
/// party, that person's own call answers with a stance, an optional offer and a line, and code puts the line into the
/// page word for word.
module RPGGen.Engine.Npc

open System
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine.Shared

/// What the person may offer (§4). Every enum is the person's own: what it holds, its own open promises, the party.
type Offer =
    | GiveItem of item: ItemId * toward: MemberId
    | Promise of cp: int * item: ItemId option * reason: string
    | PayPromise of promise: PromiseId * receiver: MemberId

/// The person's answer. Field order is the reasoning order (thinking is off): the choice, the offer, then the words.
type NpcReply =
    { Stance: Stance
      Offer: Offer option
      Says: string }

/// Stat blocks of creatures that do not talk (SRD beasts and mindless undead): they never get a spoken line.
let private speechless = set [ "wolf"; "brown-bear"; "giant-rat"; "zombie"; "skeleton" ]

/// Who could be spoken to: present, seen by the players, not in the party, alive, and able to talk.
let candidates (world: World) =
    PlayersView.present world
    |> List.filter (fun person ->
        not (List.contains person.Id world.Party)
        && person.Life = Alive
        && not (person.StatBlock |> Option.exists speechless.Contains))

/// The worlds after each page, beside their pages.
let private afterEach (pages: Page list) =
    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.tail
    |> List.zip pages

/// Presence per page, derived from the log (§5): the pages after which `who` was alive at the party's place.
let presentFor (pages: Page list) (who: CharacterId) =
    afterEach pages
    |> List.filter (fun (_, world) ->
        world.Characters.TryFind who
        |> Option.exists (fun person -> person.Location = world.PartyLocation && person.Life <> Dead))
    |> List.map fst

let private newest count (items: 'item list) = items |> List.skip (max 0 (items.Length - count))

/// What the person's call reads (§4): its agenda, its arc aim and role, the summaries of the newest 6 pages it was
/// present for, and its own newest 4 lines.
let view (world: World) (pages: Page list) (person: Character) : NpcPrompts.NpcView =
    let cast =
        world.Arc
        |> Option.bind (fun arc ->
            arc.Cast
            |> List.tryFind (fun entry ->
                entry.Bound |> Option.exists (fun (entity, _) -> entity = EntityRef.Character person.Id)))

    let said =
        pages
        |> List.choose (fun page ->
            page.Spoken
            |> Option.filter (fun line -> line.Speaker = person.Id)
            |> Option.map (fun line -> page.Input, line.Stance, line.Says))
        |> newest 4

    { Person = person
      Agenda = world.Notebook.Agendas.TryFind person.Id
      Wants = cast |> Option.bind _.Wants
      Hides = cast |> Option.map _.Role
      Seen =
        presentFor pages person.Id
        |> List.map _.Summary
        |> List.filter (fun summary -> summary <> "")
        |> newest 6
      Said = said }

/// The call's ids: the person's own items and open promises, and the party members.
let private idsFor (world: World) (person: Character) =
    { Schema.Ids.Empty with
        Items =
            World.itemsHeldBy person.Id world
            |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
            |> List.map (_.Id >> Id.item)
        Members = world.Party |> List.map Id.character
        Promises =
            Promises.opened world
            |> List.filter (fun promise -> promise.From = person.Id)
            |> List.map (fun promise -> let (PromiseId id) = promise.Id in id) }


/// The person's answer schema: its own items and open promises, the party members (an empty enum drops its case).
let schemaFor (world: World) (person: Character) = Schema.forType<NpcReply>(idsFor world person)

/// The offer as the op it stands for (§4).
let offerOp (world: World) (speaker: CharacterId) (offer: Offer) =
    match offer with
    | GiveItem(item, MemberId toward) -> TransferItem(item, Destination toward)
    | Promise(cp, item, reason) -> PromiseReward(speaker, cp, item, reason)
    | PayPromise(promise, MemberId receiver) ->
        let owed = Promises.opened world |> List.tryFind (fun owed -> owed.Id = promise)
        let cp = owed |> Option.map _.Cp |> Option.defaultValue 0
        let items = owed |> Option.bind _.Item |> Option.toList
        Op.PayPromise(promise, CharacterId receiver, cp, items)

/// The spoken words, without quotation marks or spaces around them.
let private clean (says: string) = says.Trim().Trim('"', '“', '”', '\'').Trim()

/// Who must answer, and the person's answer. No call when nobody could be spoken to; a failed call leaves the page as
/// it was before #253 (nobody spoke). Returns the line and the calls made.
let speak
    (engine: Engine)
    (world: World)
    (pages: Page list)
    (input: string)
    (actions: PlannedAction list)
    (rollText: string)
    (ct: CancellationToken)
    =
    task {
        match candidates world with
        | [] -> return None, []
        | people ->
            use span = Telemetry.span "speaker"
            let ids = people |> List.map (_.Id >> Id.character)

            let! chosen, _, speakerCall =
                Llm.runJson<Schema.SpeakerReply>
                    engine.Speaker
                    "SpeakerReply"
                    (Schema.speakerReply ids NpcPrompts.nobody)
                    (NpcPrompts.speakerUser world input actions people)
                    ct

            let person =
                match chosen with
                | Ok reply ->
                    span.Tag("rpggen.speaker", reply.Speaker)
                    people |> List.tryFind (fun person -> Id.character person.Id = reply.Speaker)
                | Error error ->
                    span.Fail error
                    None

            match person with
            | None -> return None, [ speakerCall ]
            | Some person ->
                use npcSpan = Telemetry.span "npc"

                let! answered, _, npcCall =
                    Llm.runJson<NpcReply>
                        engine.Npc
                        "NpcReply"
                        (schemaFor world person)
                        (NpcPrompts.npcUser world (view world pages person) input actions rollText)
                        ct

                match answered with
                | Ok reply when clean reply.Says <> "" ->
                    let line =
                        { Speaker = person.Id
                          Stance = reply.Stance
                          Says = clean reply.Says
                          Offered = reply.Offer |> Option.map (offerOp world person.Id) }

                    npcSpan.Tag("rpggen.spoken", Json.serialize line)
                    return Some line, [ speakerCall; npcCall ]
                | Ok _ ->
                    npcSpan.Fail "the person said nothing"
                    return None, [ speakerCall; npcCall ]
                | Error error ->
                    npcSpan.Fail error
                    return None, [ speakerCall; npcCall ]
    }

// ---------- The line in the page (§6) ----------

/// The stream replacer's state: text held back while it could still be the start of the mark, and how many marks it
/// has replaced.
type Placing = { Pending: string; Placed: int }

let placing = { Pending = ""; Placed = 0 }

let private quoted (says: string) = $"“{says}”"

/// The longest end of `text` that could be the start of the mark.
let private heldBack (text: string) =
    let mark = NpcPrompts.lineMark

    [ min (mark.Length - 1) text.Length .. -1 .. 1 ]
    |> List.tryFind (fun size -> mark.StartsWith(text.Substring(text.Length - size), StringComparison.Ordinal))
    |> Option.defaultValue 0

/// One streamed delta: the text that may be shown now, with the first mark replaced by the quoted line and any later
/// mark dropped. The mark never reaches the reader, split across deltas or not.
let rec feed (says: string) (state: Placing) (delta: string) =
    let text = state.Pending + delta
    let index = text.IndexOf(NpcPrompts.lineMark, StringComparison.Ordinal)

    if index >= 0 then
        let line = if state.Placed = 0 then quoted says else ""
        // The rest may hold another mark, or the start of one.
        let shown, final =
            feed
                says
                { Pending = ""
                  Placed = state.Placed + 1 }
                (text.Substring(index + NpcPrompts.lineMark.Length))

        text.Substring(0, index) + line + shown, final
    else
        let held = heldBack text

        text.Substring(0, text.Length - held),
        { state with
            Pending = text.Substring(text.Length - held) }

/// What is still held back when the stream ends (the start of a mark that never finished): shown as written.
let finish (state: Placing) = state.Pending

/// Words only, any case, for "the line is already in the text": quotation marks, punctuation and spaces aside.
let private words (text: string) = Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim()

/// The finished narration with the line in it (§6): as streamed when the mark was placed or the line is already there
/// word for word; otherwise the line after the first paragraph, as "<name> says, “<line>”". True when it fell back.
let settle (name: string) (says: string) (placed: int) (narration: string) =
    if placed > 0 || (words narration).Contains(words says) then
        narration, false
    else
        let line = $"{name} says, {quoted says}"

        match narration.IndexOf("\n\n", StringComparison.Ordinal) with
        | -1 -> narration + "\n\n" + line, true
        | index -> narration.Substring(0, index) + "\n\n" + line + narration.Substring(index), true
