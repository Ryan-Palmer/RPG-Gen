/// The ways to tell a journey that code tells (#348, #461): the walk, its nights and the foes ahead. The engine's
/// `JourneyStep` picks them in turn, so a list is told to its end before it begins again. Each is true whatever the
/// state is: one hero or six, any land, weather and hour, walked for half an hour or all day. So none has "they" for the
/// party, nor a verb that needs to know how many there are, and none makes up a deed or a mood. Few count the hours, and
/// none says where the party set out: a sum at the start of every page tired four readers of four.
///
/// Slots: {party} the heroes' names; {goal}, {place} places; {walk} "six and a half hours"; {nights} "a night", "two
/// nights"; {day} "second"; {hour} "dawn", "dusk" or "night"; {passing} one of `passing`. A capital ({Nights}) begins a sentence.
module RPGGen.Core.Tables.Journeys

/// One way to say it by day, and when it is dawn, dusk or night.
type ByLight = { Day: string; Dark: string }

let private byLight day dark = { Day = day; Dark = dark }

/// Where the party is when something stops it on its first day.
let along =
    [ byLight "{party} took the road to {goal}." "It was {hour} on the road to {goal}, with {party} on it."
      byLight
          "The road to {goal} had taken {party} {walk} so far."
          "The road to {goal} had taken {party} {walk} so far, and it was {hour}."
      byLight "The road to {goal} ran on, and {party} with it." "{Hour} found {party} on the road to {goal}."
      byLight "For {party}, {goal} still lay some way off." "At {hour}, {goal} still lay some way off for {party}."
      byLight
          "On the road to {goal}, {party} slowed to a stop."
          "On the road to {goal}, at {hour}, {party} slowed to a stop."
      byLight
          "{party} set out for {goal}, and did not get there at once."
          "{party} set out for {goal}, and at {hour} had come only part of the way."
      byLight
          "{party} still had some road to walk to {goal}."
          "At {hour}, {party} still had some road to walk to {goal}."
      byLight
          "It was {walk} since {party} had set out for {goal}."
          "It was {hour}, and {walk} since {party} had set out for {goal}."
      byLight
          "The way to {goal} was not an empty one for {party}."
          "At {hour}, the way to {goal} was not an empty one for {party}."
      byLight "{party} had the road to {goal} underfoot." "At {hour}, {party} had the road to {goal} underfoot." ]

/// Where the party is when something stops it on a later day, with its nights.
let laterDay =
    [ byLight
          "{party} had come to the {day} day on the road to {goal}."
          "{party} had come to {hour} on the {day} day on the road to {goal}."
      byLight
          "{party} had slept {nights} beside the road to {goal}, and had walked on."
          "{party} had slept {nights} beside the road to {goal}, and now it was {hour} on the {day} day."
      byLight
          "It was the {day} day on the road to {goal} for {party}."
          "It was {hour} on the {day} day, with {party} on the road to {goal}."
      byLight
          "{Nights} on the road had not brought {party} to {goal} yet."
          "{Nights} on the road had not brought {party} to {goal} yet, and it was {hour} on the {day} day."
      byLight
          "The road to {goal} took {party} through {nights} and into the {day} day."
          "The road to {goal} took {party} through {nights}, and it was {hour} on the {day} day."
      byLight
          "{party} had broken camp on the {day} day, and {goal} still lay ahead."
          "At {hour} on the {day} day, {goal} still lay ahead of {party}." ]

/// The whole of a journey with nights that nothing stopped, each in a shape of its own: told always as a night, a sight
/// and an arrival, five of them were one page to four readers. What the place looks like may follow, so each ends with
/// the place; when it is not day, its hour goes between, and any news of the weather comes after. One is short, with no sight.
let quiet =
    [ "{party} slept {nights} on the way. {passing} On the {day} day the road came to {place}"
      "{passing} After that {party} had only road, and {nights} in camp, and then {place}"
      "{passing} On the {day} day, {party} came to {place}"
      "The road kept {party} out for {nights}, and had one thing worth remembering. {passing} Then the road reached {place}"
      "{passing} There was little else to look at in {nights} on the road, but on the {day} day {party} came to {place}"
      "It took {party} {nights} in the open, and part of the {day} day, to reach {place}"
      "{party} spent {nights} in camp. {passing} The {day} day's walk ended at {place}"
      "{passing} By then {party} had slept {nights} beside the road, and before the {day} day was out the road reached {place}" ]

/// What there was to see on such a journey, so that each has something of its own. Small things in passing, with nobody
/// there and nothing to do about them; and true in any land, season, weather and hour.
let passing =
    [ "Somebody had scratched out the number on a milestone, and had written a kinder one beside it."
      "There was a boot on top of a post, and a mile further on there was the other one."
      "Somebody had cut a chair into a boulder, with a place for a cup."
      "A dog with no master in sight came along for a mile, and then went home."
      "A signpost on the way had three arms, and somebody had carved a hand on the end of each, one with a ring on."
      "Somebody had left a ladder against a boulder no higher than a table."
      "There was a neat heap of stones with a flat one on top, and scratched into the flat one was the word 'enough'."
      "A fox sat and watched the road, as if it had paid for its seat."
      "An old wall kept the road company for a mile, and somebody had mended one yard of it beautifully."
      "A bench stood by the road, set with some care to face away from it."
      "One post along the way wore a hat, and it suited the post."
      "A crow kept pace for a while, always a little way ahead."
      "Somebody had scratched a board for a game into a flat rock, and by the marks beside it the same player had lost nine times."
      "The name of the road was cut into a boulder, and under it, in another hand, was a ruder one."
      "A sign on a post asked callers to wipe their feet, with no house in sight."
      "Two boulders leaned together like old friends, and somebody had cut a smile into each."
      "There was a scarecrow by the road with nothing near it to guard."
      "Somebody had begun to edge the road with white stones, and had given up after ten."
      "Somebody had piled up stones in the shape of a horse, and had been very pleased with the ears, for there were four."
      "A gate stood shut beside the road without any fence, and a path had been worn round it."
      "Somebody had painted a small blue window on a rock, with a flowerpot on the sill."
      "Half a cartwheel stood upright in the ground, like a sun that had stuck on its way up." ]

/// The arrival was only at a stage.
let further =
    [ "The road did not end there: {goal} lay further off."
      "{Goal} lay further on."
      "The way went on from there, and {goal} still lay ahead." ]

/// The weather, when it is another than on the last journey: any words of the state's ("cold rain off the sea").
let weather =
    [ "The weather came along too: {weather}."
      "There was weather along the road: {weather}."
      "The weather on the road was this: {weather}." ]

/// Another land has a weather of its own (#592): after the words for the arrival.
let weatherThere =
    [ "There the weather was its own: {weather}."
      "The weather there was another: {weather}."
      "The road's weather had stayed behind, and here it was this: {weather}." ]

/// The weather stops the party on a later day: one of the road's own skies ("thick fog").
let weatherTurned =
    [ "The weather changed to {weather}, and there the walk stopped."
      "Then the weather turned, and there was {weather}, and the walk came to a stop."
      "There was {weather} all at once, and it brought the walk to a stop." ]

/// The same when the sky clears: no reason to stop, unless it is told as one.
let skyCleared =
    [ "Then the sky cleared from one end to the other, and that was worth a stop."
      "The sky cleared all at once, and that brought the walk to a stop." ]

/// Wolves ahead. Each says that they are a danger, that they are some way off, and that nothing has happened yet; that
/// last seldom at the end, where it tired the readers. {who}: "a grey wolf and a scarred wolf", so nothing counts them.
let wolves =
    [ "Some way ahead, {who} stood across the road, lean and low to the ground, and did not give way. Nothing had sprung yet. That was how wolves stood before a hunt."
      "{Who} had come out onto the road some way ahead, lean and hungry, and had caught the scent of {party}. So far there was only the stare. The next move might be a rush."
      "A low growl came from some way ahead. Nobody had been bitten yet, but {who} stood on the road there, lean and hungry, and did not give way."
      "{Who} stood on the road some way ahead, lean and hungry, all teeth. There had been no growl yet, and no step back either."
      "The road was not safe. {Who} had stopped on it some way off to scent the air, hungry, and had not yet decided whether {party} would be worth the run."
      "Some way off, {who} left the verge and took the middle of the road. There had been no rush yet, but hungry wolves did not stand in the open for nothing."
      "Some way ahead, {who} got up from the road, lean and hungry. Nothing had come closer yet, but the look that came down the road was the look that wolves gave to meat."
      "{Who} stood on the road some way ahead without a sound, lean and hungry, and for now came no closer. A howl would have been better." ]

/// Robbers ahead: "a tall bandit".
let robbers =
    [ "Some way ahead, {who} stood in the middle of the road, in patched leather, masked to the eyes. Nobody had called out yet, and no weapon was drawn, but those were not clothes for giving directions in."
      "The road was watched. So far there had been no word and no blow, but some way ahead {who} waited beside it to rob whoever came by, in patched leather, masked to the eyes."
      "Nothing had happened yet. But some way ahead, in patched leather and masked to the eyes, {who} meant to rob whoever came next down that road, and next came {party}."
      "Honest people did not cover their faces to stand by a road. Some way ahead, in patched leather, {who} had done just that, and meant to rob whoever came by. Nobody had been robbed yet."
      "Some way off, {who} stepped out onto the road in patched leather, masked to the eyes. It was going to be a robbery, but it had not begun yet."
      "A robbery was waiting some way ahead, and had not started yet. {Who} had taken the middle of the road for it, in patched leather, masked to the eyes."
      "{Who} had chosen a spot by the road some way ahead, in patched leather, masked to the eyes. It was a good spot to take purses from, though none had been asked for yet."
      "It was easy to see what was coming. Some way ahead, {who} stood by the road in patched leather, masked to the eyes. No blade was out yet, and the robbery was still only a plan." ]

/// Any other foes, left by a road by the story: "Rust Hound, a dog of rusted plates,".
let others =
    [ "Some way ahead, {who} stood on the road and meant harm. Nothing had happened yet."
      "Still some way off, {who} stood on the road ahead, and meant harm to whoever came along it. So far there had been no blow."
      "The road ahead was not safe. There had been no blows yet, but some way off {who} had caught sight of {party}, and did not make room."
      "No harm had been done yet. But some way ahead {who} stood on the road, and meant to do it."
      "No blow had been struck yet. But some way off, {who} stood in the middle of the road, ready for a fight."
      "Some way ahead, {who} had seen {party} already, and plainly meant harm. There had been no word and no move yet." ]

/// Somebody the party met stays where they are when it goes on (#483): the page's first sentence. {stayed}: "the weaver",
/// "Elias and the potter", so nothing counts them.
let stayed =
    [ "{Party} went on without {stayed}."
      "{Stayed} stayed behind."
      "{Stayed} did not come along."
      "The road took {party} on, but not {stayed}."
      "{Party} set out, and {stayed} stayed."
      "{Stayed} did not go with {party}." ]

/// Somebody the party has the job of bringing goes with it.
let cameAlong =
    [ "{Along} came along with {party}."
      "{Party} set out, and {along} went too."
      "{Along} took the road with {party}." ]
