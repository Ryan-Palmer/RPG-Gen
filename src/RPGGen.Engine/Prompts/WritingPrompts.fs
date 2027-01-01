/// What a letter, a note or a book says (docs/design/paper-read.md). It is asked for when a hero reads one that has no words in the log yet,
/// before the page is written. The writer reads only what the players have read and the clues on offer here: no truth of the DM's.
/// No example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.WritingPrompts

open RPGGen.Core

let writer =
    [ "You write what a letter, a note, a book or another writing says in an illustrated D&D storybook. A hero has just read it, and the players are told what it says."
      ""
      "- One or two plain sentences, at most 50 words: who wrote it and for whom, as far as it shows, and what it tells, asks or orders."
      "- Say something definite that the players can use: a name, a place, a sum, a time or an order."
      "- The hero can read every word of it, whatever it looks like: never say that it is in a cipher, unreadable, broken off or vague."
      "- A book, a journal or a ledger holds many entries: tell the one that matters most to the party, with its name and its sum, place or time. Never only what kind of entries it has."
      "- Take it from the story below: its people, places, jobs and troubles, and where the writing was found. Never contradict the story. When the story already says what is in this writing, that is what it says."
      "- The writing knows only what the one who wrote it knew. Where the story has a question that nobody has answered, the writing does not answer it."
      "- When a clue is listed that such a writing could hold, the writing holds it, in its own words. Else leave the clues out."
      "- Report what it says. No light, sound or feeling, and nothing that happens while it is read." ]
    |> String.concat "\n"

let user (world: World) (pages: Page list) (input: string) (reading: Writings.Reading) =
    let veil = Strangers.veil (Strangers.ofPages pages)

    let look =
        match reading.Item with
        | Some item when item.Description <> "" -> $"{item.Name}: {item.Description}"
        | _ -> Writings.name reading

    let jobs =
        [ for quest in world.Quests.Values do
              if quest.Status.IsActive then
                  $"- {quest.Title}: {quest.Goal}" ]

    let clues = [ for _, clue in Notebook.cluesOnOffer world pages.Length -> $"- {clue.Text}" ]

    let section title lines = if List.isEmpty lines then [] else "" :: title :: lines

    let madeOut = if reading.Hard.IsSome then " The hero has made out all of it." else ""

    [ $"THE WORLD: {world.Bible.Genre}. {world.Bible.Tone}"
      yield! Slice.storySoFar (Slice.withShortAccount pages) |> List.map veil
      yield! section "THE PARTY'S JOBS:" (List.map veil jobs)
      yield! section "THE LATEST PAGE:" (pages |> List.tryLast |> Option.map (_.Narration >> veil) |> Option.toList)
      yield! section "CLUES ON OFFER HERE:" clues
      yield! section "THE WRITING:" [ veil look + madeOut ]
      yield! section "THE PLAYER WRITES:" [ input.Trim() ]
      ""
      "What does the writing say?" ]
    |> String.concat "\n"

/// The page's note, for both writers. `now`: the world after what was read is in it.
let note (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) (said: string) =
    [ for reading, isRead in Writings.onPage before pages said mechanics.Played do
          let reader = before.Characters[reading.Reader].Name
          let name = Writings.name reading

          match isRead, now.Facts.TryFind(Writings.key pages.Length reading) with
          | true, Some words ->
              $"\n\nWHAT THE WRITING SAYS: {reader} reads {name} and understands it. {words} The page tells the reader this, names and numbers included, before anything else happens. It is settled: add nothing else that it says."
          | false, _ ->
              let why =
                  match reading.Hard with
                  | Some Writings.Strange -> $"it is in a script or a cipher that {reader} does not know"
                  | _ -> "the writing is spoilt and the words cannot be made out"

              $"\n\nNOT READ YET: {reader} cannot read {name}, because {why}. The page says that this is why. The writing is still there for another try."
          | true, None -> () ]
    |> String.concat ""
