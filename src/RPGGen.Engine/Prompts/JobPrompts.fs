/// Side jobs in words (#272, docs/design/jobs-place.md): code rolls a place and its trouble, the model dresses it for this world.
/// It is never told what is hidden, so it cannot give it away.
module RPGGen.Engine.JobPrompts

open RPGGen.Core

let writer =
    [ "You are the dungeon master of an illustrated D&D storybook. Somebody in the town asks the party for help. Code gives you the facts, and you word them for this world. Write only what you are asked for under WRITE NOW."
      ""
      "- Keep every fact: who asks, what it costs them, what they ask for, and when it is done. Add no fact of your own that changes them."
      "- Be concrete: a thing one could draw, a sum somebody owes. Plain words, short sentences. No mood words."
      "- The one who asks says what they believe, and is sure of it. Never hint that there is more to it."
      "- Nothing hurries, so there is no deadline."
      "- Keep to the world's tone and limits."
      "- The job is no part of the main story, and does not need its people and things." ]
    |> String.concat "\n"

/// The request for `roll`, at the party's place.
let user (world: World) (pages: Page list) (roll: JobRoll) =
    let trouble = roll.Trouble
    let text = Jobs.filled roll ("the " + roll.Place.Name)

    [ yield (Slice.stateSlice world pages).TrimEnd()
      match world.Arc with
      | Some arc ->
          yield ""
          yield $"THE MAIN STORY, which the job does not touch: {arc.Throughline}"

          for entry in arc.Cast do
              yield $"- {entry.Name}: {entry.Role}"
      | None -> ()
      yield ""
      yield "THE JOB:"
      yield $"- Who asks: {roll.Asker}, {trouble.Asker.Look}. New to the party, and in the town now."
      yield $"- What it costs them: {text trouble.Why}"
      yield $"- What they ask: {text trouble.Goal}"
      yield $"- The place: a {roll.Place.Name}, outside where the party is now. {roll.Place.See}"
      yield $"- There: {roll.First}, {trouble.First.Who.Look}; and {roll.Second}, {trouble.Second.Who.Look}."
      yield ""
      yield "WRITE NOW: this job. Each field is one or two short sentences, or a name."
      yield
          "- PlaceName: the place's own name, new, that also tells what kind of place it is. PlaceLook: what one sees on coming there."
      yield
          $"- AskerLook, FirstLook, SecondLook: how {roll.Asker}, {roll.First} and {roll.Second} look, with their work. Something one could draw."
      yield "- Why: what it costs the one who asks, so that a stranger would care."
      yield
          "- Goal: what the one who asks would tell a stranger: what to do, where, and when it is done. Use the place's name exactly as you wrote it."
      yield "- Title: the job's name, two to five words." ]
    |> String.concat "\n"
