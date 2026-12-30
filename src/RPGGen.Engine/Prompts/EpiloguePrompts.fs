/// The Narrator's request for the epilogue (#581, docs/design/epilogue.md). It holds the picked people and how the book
/// ended, and not the state: what the players were never told is not in it.
module RPGGen.Engine.EpiloguePrompts

open System
open RPGGen.Core

let private person (place: string) (told: Epilogue.Told) =
    let who = told.Who

    let part =
        match told.Part with
        | Epilogue.Comes -> $"is at {place}, and talks with the party"
        | Epilogue.SendsWord -> $"is not at {place}: their own words come in a letter, or by somebody who saw them"
        | Epilogue.Died -> "is dead. Another speaks of them; they do not appear, and say nothing"

    [ yield $"- {who.Name}{Slice.bracket who.Pronouns}, {who.Visual.Trim().TrimEnd '.'}: {part}."
      yield $"  What is so: {told.Fact}"
      for page in told.Pages do
          yield $"  From the story: {page}" ]

/// `world`: once the months have gone by; `pages`: the book's.
let request (world: World) (pages: Page list) (epilogue: Epilogue.Epilogue) =
    let place = world.Locations[epilogue.Place]

    let heroes, fallen =
        world.Party
        |> List.map (fun id -> world.Characters[id])
        |> List.partition (fun hero -> hero.Life <> Dead)

    let named (people: Character list) =
        people |> List.map (fun who -> who.Name + Slice.bracket who.Pronouns) |> String.concat ", "

    let lasting =
        pages
        |> List.tryLast
        |> Option.map (fun page -> PlayersView.ownWords page |> _.Trim())
        |> Option.defaultValue ""

    String.Join(
        "\n",
        [ yield $"THE BOOK: {world.Bible.Title}. {world.Bible.Genre}. {world.Bible.Tone}"
          yield $"THE PARTY: {named heroes}."
          if not fallen.IsEmpty then
              yield $"Dead since the story: {named fallen}."
          yield ""
          yield "HOW THE STORY ENDED (its last page, told already):"
          yield lasting
          yield ""
          yield $"SOME MONTHS LATER. The party is at {place.Name}, in the early evening."
          yield $"THE PEOPLE TO TELL OF ({epilogue.People.Length}, and nobody else):"
          yield! epilogue.People |> List.collect (person place.Name)
          yield ""
          yield
              "THIS IS THE PAGE AFTER THE END OF THE BOOK. Tell how the party hears what became of each of these people, in this order. The rule to end on a moment that invites the next deed does not hold: there is no next deed. The page may run to 200 words."
          yield
              "- What each did with the party is told only as the lines above have it. Say nothing of the past that they do not say: no other deed, debt, promise, meeting or death, and no reason for one."
          yield
              "- What each has done in the months since is yours: one small thing of everyday life, which follows from their lines. They tell it in their own words, in quotation marks, unless they are dead."
          yield
              "- What the story left open stays open. Nobody explains it, guesses at it or brings news of it, and no danger, task or stranger comes."
          yield
              "- The party listens and answers, as people who have rested. The last sentence is about the people, and closes the book." ]
    )
