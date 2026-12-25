# Counting what players typed

`lines.tsv` has lines that players typed at a place on the road: n, what the page had told them, the line, the reason they gave. The last column, when there is one, is what the game then showed them.
Judge each line by itself, strictly. One line for each, with tabs between:

n, ACT yes/no, REASON yes/no, ANSWERED yes/no/-

- ACT: the line does something definite with a thing, person or place that the text in front of the player names. "Go on", "look around" and "search the area" are no.
- REASON: the reason says what this player wants to know or bring about, from what the text said. "To be thorough", "might be useful" and "it is odd" are no.
- ANSWERED: does what the game showed answer the line, so that the player would feel taken at their word? "-" if there is no last column.

Nothing else in your answer.
