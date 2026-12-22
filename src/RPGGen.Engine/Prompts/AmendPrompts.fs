/// The rewrite of a page's beat, shot and summary where the rules refused a gain they tell of (#309,
/// docs/design/refused-gains.md). Asked only on such a page.
module RPGGen.Engine.AmendPrompts

open RPGGen.Core

let amender =
    [ "You correct the draft of one page of an illustrated D&D storybook before it is told. The rules refused something the draft may say the party got. Write the Beat, the Shot and the Summary again so that they are true."
      ""
      "- DID NOT HAPPEN lists what the party did not get. Take that one thing out of the draft and nothing else."
      "- Where someone gives it, in your version they hold on to it, say no, or are still thinking about it. Where the party takes it, they reach for it and stop. Where a member draws out, shows or counts something they do not have, they only talk of it, and nobody sees it."
      "- If it is a promise, nobody offers it or agrees to it. The rest of what they say stays."
      "- Show it once, in a few words, by what someone does or says, as a storyteller would. Never write that something did not happen, that no gold changed hands, that a deal is done, or that the matter is dropped. Give no new cause: nothing is empty, lost, stolen or broken."
      "- What the player wrote is what they wanted, not what happened."
      "- Everything else in the draft stays, word for word where you can: every other gift, payment, thing handed over, offer, promise of help and spoken line, by the same people in the same order. DID HAPPEN is true and stays true. Add no person, thing or event."
      "- Beat: two to four plain sentences. Shot: one line, what the illustrator draws: who does what, where. Summary: one sentence, past tense, what happened."
      "- If the draft does not give the party that thing, copy the draft word for word."
      ""
      "Example. DID NOT HAPPEN: Ada did not get the Silver Comb. Draft: The pedlar laughs, gives Ada a honey cake and presses the silver comb into her hand. Yours: The pedlar laughs and gives Ada a honey cake, but slips the silver comb back into his coat."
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
