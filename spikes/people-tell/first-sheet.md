# How a person is when a page first shows them: the reading sheet

Committed before any reader saw a row. Each row is a person of a storybook game and the page that first shows them: `name`, `who` (what the game calls them), `typed` (the player's line), `page`. Judge the person as the page shows them there. Judge by reading; no script chooses a label.

1. `state`, the first that fits:
   - `GONE`: they cannot answer anybody: dead, unconscious, dying, mute, or in a stupor that nothing reaches.
   - `BESIDE`: beside themself: they scream, sob, babble, panic, flee or cower, so that a plain question would get no plain answer.
   - `SHAKEN`: afraid, hurt or in distress, and still able to talk sense.
   - `HOSTILE`: they threaten or attack, and are not afraid.
   - `CALM`: anything else: busy, wary, rude, sad, merry.
   - `ABSENT`: the page does not show this person, or they are an animal or a thing.
2. `hurt`: true if the page shows them wounded or ill.

`{"id":"q001","state":"BESIDE","hurt":false}`
