# Counting what players typed

`lines.tsv` has lines that players typed at a place on the road, with tabs between: n, what the arrival page told, what they were shown last (or "-"), the line, the reason they gave, what the game then showed them.
Judge each line by itself, strictly. One line for each n, in order, with tabs between:

n, ACT yes/no, REASON yes/no, ANSWERED yes/no, FOLLOWS yes/no/-, PERSON yes/no

- ACT: the line does something definite with a thing, person or place that the text in front of the player names. "Look around" and "search the area" are no.
- REASON: the reason says what this player wants to know or bring about, from what the text said. "To be thorough", "might be useful" and "it is odd" are no.
- ANSWERED: does what the game showed answer the line, so that the player would feel taken at their word?
- FOLLOWS: is the line about something that the text shown last brought in, and not only about what the arrival told? "-" if nothing was shown before.
- PERSON: is the line said to, asked of or done with a person who is there in front of the player? Knocking, calling and waiting for somebody not yet seen is no.
