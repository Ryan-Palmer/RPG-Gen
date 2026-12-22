/// The rewrite of a page's beat, shot and summary where the rules refused a gain they tell of (#309,
/// docs/design/refused-gains.md). Asked only on such a page.
module RPGGen.Engine.AmendPrompts

open RPGGen.Core

let amender =
    [ "You correct the draft of one page of an illustrated D&D storybook before it is told. The rules refused something the draft may say the party got. Write the Beat, the Shot and the Summary again so that they are true."
      ""
      "- DID NOT HAPPEN lists what the party did not get. In your version it never reaches them: nobody hands it over, nobody takes, holds, shows, counts or pockets it. If it is a promise, nobody makes that offer or agrees to it."
      "- Say so plainly, in the Beat and in the Summary: the person keeps it, turns them down or lets the matter drop, or the thing is not there."
      "- What the player wrote is what they wanted, not what happened."
      "- Everything else in the draft stays: the same people doing and saying the same things, in the same order. DID HAPPEN is true and stays true. Add no new person, thing, offer or event."
      "- Beat: two to four plain sentences. Shot: one line, what the illustrator draws: who does what, where. Summary: one sentence, past tense."
      "- If the draft already agrees with all this, write it again unchanged." ]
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
