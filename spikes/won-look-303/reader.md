# Reading task
Each block in pages.txt is one page of a D&D storybook written by a program. A party member made a looking roll
(perception, searching, recalling, reading a person). WON means the roll succeeded. BEAT is what the page tells the
player. OPS is hidden bookkeeping the player does not see. ON OFFER is a clue the storyteller could have given.
For every block write one line: the P number, then a space-separated code for each question, then a dash and at most 8 words why.
The groups are WON-MISS, WON-NOOFFER and LOST-FOUND; answer per group.

WON-MISS and WON-NOOFFER (judge the member whose looking roll WON; if several, the best result):
 1. ACT: S = they search, examine, listen, study or try to learn something; W = they keep watch or stand guard while something else goes on; O = really another act (a blow, grabbing, climbing) that was rolled as a look
 2. GAVE: A = the beat answers what they were looking for, or gives a definite new thing (who, what, where, how); V = only something vague (a shape, a movement, a sound, a sense) that leaves the look unanswered; K = only what was already plain; N = says there is nothing, or the look is not answered at all
 3. AIM (WON-MISS only, else -): T = aimed at the subject of a clue on offer; B = a broad look around that could turn it up; E = aimed at something else
 4. FIT (WON-MISS only, else -): Y = the clue as worded could have been found by this look in this place at this moment; T = it could not, because it is worded as somebody telling or having said it; N = it could not for another reason
 5. TOLD (WON-MISS only, else -): W = the beat gives the whole clue all the same; P = part of it; O = the beat does not give it but OPS writes it down; N = neither
LOST-FOUND: one code
 HOW: R = somebody else's won roll or successful act turned up the clue; C = the clue came with a cost or a turn for the worse caused by the failure; F = it was simply given, though the look failed

Judge only from the block. Do not guess what the results should show. Write all lines, in order, to the output file you are given, nothing else in it.
