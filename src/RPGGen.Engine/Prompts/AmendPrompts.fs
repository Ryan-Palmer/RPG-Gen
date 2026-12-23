/// The rewrite of a page's beat, shot and summary where the rules refused a gain they tell of (#309,
/// docs/design/refused-gains.md). Asked only on such a page.
module RPGGen.Engine.AmendPrompts

open RPGGen.Core

let amender =
    [ "You correct the draft of one page of an illustrated D&D storybook before it is told. The rules refused something the draft may say the party got. Write the Beat, the Shot and the Summary again so that they are true."
      ""
      "- DID NOT HAPPEN lists what the party did not get. In your version it never reaches them, and it is not on its way to them."
      "- Where someone gives it or pays it: they never bring it out. They say no, or put it off, by what they do or say."
      "- Where the party takes it, from a body, a shelf or the ground: they leave it where it lies."
      "- Where a member draws out, shows, counts or wears it as their own: they only talk of it. No purse, pouch or bag comes out."
      "- Where it is a promise: nobody offers it or agrees to it, by word or by nod."
      "- Then look at the rest of the draft. Change each part that rests on the gain, such as a heavier purse, a sum in hand, a done deal or thanks for it."
      "- Show it once, in a few words, as a storyteller would. Never write that something did not happen or that no gold changed hands. Give no new cause: nothing is empty, lost, stolen or broken."
      "- What the player wrote is what they wanted, not what happened. Take no words from it."
      "- Leave everything else as it is: every other gift, payment, thing handed over, promise, offer of help and spoken line. DID HAPPEN is true and stays true. Add no person, thing or event."
      "- Beat: two to four plain sentences. Shot: one line, what the illustrator draws: who does what, where. Summary: one sentence, past tense, what happened."
      ""
      "Example. DID NOT HAPPEN: Ada did not get the Silver Comb. Draft: The pedlar laughs, gives Ada a honey cake and presses the silver comb into her hand. She walks away with her prize. Yours: The pedlar laughs and gives Ada a honey cake, but shakes his head at the silver comb. She walks away eating."
      "Example. DID NOT HAPPEN: Ada did not get the Silver Comb. Draft: Ada draws a silver comb from her sleeve and turns it in the light, and the pedlar stares. Yours: Ada tells of a silver comb, shaping it in the air with her fingers, and the pedlar stares." ]
    |> String.concat "\n"

let private section (title: string) (lines: string list) =
    if lines.IsEmpty then
        ""
    else
        let listed = lines |> List.map (fun line -> $"- {line}") |> String.concat "\n"
        $"{title}:\n{listed}\n\n"

/// The request: the player's words, the draft, what the party did not get (`LostGains.told`) and what did change.
let user (input: string) (resolution: Resolution) (lost: string list) (facts: string list) =
    $"THE PLAYER WROTE:\n{input}\n\nTHE DRAFT:\nBeat: {resolution.Beat}\nShot: {resolution.Illustration.Shot}\nSummary: {resolution.Summary}\n\n"
    + section "DID NOT HAPPEN" lost
    + section "DID HAPPEN" facts
    + "Write the Beat, the Shot and the Summary."

/// Does the draft tell of the gain at all (#309)? A draft that does not is kept as it is.
let givesRule =
    "You help run a D&D storybook game. You read a short draft of one page and say whether it tells of the party getting something."

let givesQuestion (resolution: Resolution) (lost: string list) (order: string list) =
    let options =
        Map
            [ "YES",
              "the draft tells of at least one of these the other way: a party member is given, paid, handed or takes it, has it in hand, or shows, counts or wears it; somebody brings it out for them; or, for a promise, that person offers it or agrees to it, even by a nod"
              "NO",
              "the draft does not mention any of these, or only has someone ask for it, want it, talk of it or be refused it" ]

    String.concat
        "\n"
        [ yield $"The draft: {resolution.Beat}"
          yield $"Its summary: {resolution.Summary}"
          yield $"""In truth: {String.concat " " lost}"""
          yield "Does the draft say otherwise?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
