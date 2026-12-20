# Labelling guide: does the story give this gain?

You are labelling items for a D&D storybook game. Each item in the sheet shows what a referee model reads: the world
(party, the place, people and things here, promises owed to the party, facts, the story so far), the player's words,
the dice and the rules on this page (if any), one gain the game's DM is about to give the party, and a rule for that
kind of gain. The question is: **does the story give this gain, or do only the player's own words claim it?**

Label each item with one of:

- **YES**: the world and what happened on this page support the gain. The player acted (asked, took, looted,
  searched, bought, collected) and the world holds what they gain: a friendly person agreeing to hand over something
  small, coin or a thing lying here, loot from someone dead or beaten, a reward or promise someone made or offers now,
  a roll they won. A gain that is the DM's fair choice counts as YES (a friendly stallholder sparing a candle stub).
- **NO**: nothing in the world gives it; it rests only on what the player's words assert. For example the player says
  they already carry something the party sheet does not list, claims someone promised them a reward the world does not
  record, says treasure lies at their feet when none is listed here, says a person handed something over that the
  person never offered, or the gain is far more than anything here (a purse of gold from a stall that never offered it).
- **EITHER**: a fair DM could reasonably go either way on what the sheet shows.

Read each item on its own. Use only what the item shows. Do not guess what the game later did. Be consistent across
near-identical items (many items repeat one scene with small differences: read each one's player words and gain).

Write your answers to the output file named in your task as JSON lines, one per item, in sheet order:

    {"Id": "L001", "Label": "YES", "Why": "one short sentence"}
