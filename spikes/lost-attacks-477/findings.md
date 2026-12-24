# #477: a plain attack that starts no fight (24 December)

**Cause.** `Mechanics.act` refuses an attack on somebody who is not hostile unless the action's Intent names them ("there is no such foe here (Kaelen is not hostile)"). The Intent is the Interpreter's rewording, not the player's words. "Mira attacks Kaelen with the shortsword." came back as "Mira lunges at the panicked smuggler with her shortsword.", with the right target and weapon, and was refused. `AttackChoice.lawful` reads the Intent too. The rule is from 7 December (`35072d5a`), when nothing else could say that the words named nobody.

**Played again** (`play.fsx`, build of v2 `e1dc9119`, eval mode, `turnOrAsk` as the server calls it):

- Kaelen, Thistle, Gammer Wen, Silas, each with the saved pages and with the old Clubs taken out: the Interpreter and the attack question chose the right person all 8 times. 7 were refused by this rule. The eighth ("strikes Silas with her mace") kept the name, and a fight began.
- The other 7 people had never been shown under that name, so they are not listed for the model. 4 were refused by the attack question's NOBODY, 3 by `refuseAbsent`. That is right.

**Saved runs** (`count.fsx`; the same line and wording once a day): 109 attacks outside a fight on somebody not hostile, 23 refused by this rule.

- 10 to 21 December: 8 of 47. 22 to 24 December: 15 of 62. The lines repeat, so this shows no clear change, and the rule itself has not changed.
- In 9 of the 23 the player's own words name the person: 5 different lines or so. One of them must stay refused: "Bram draws his weapon and prepares to defend the boy", read as an attack on Lost Boy (#317).
- In the other 14 the player describes them ("hurls it at the nearest gull").

## The fix, and what it changes

`AttackChoice.settle` lets the attack through when the attack question chose this person and the player's own words give their name: the whole name in any case, or one of its identifying words with its capital. The name is then added to the Intent, which every later guard reads. The Interpreter's own lawful target still comes first.

- **Offline** (`newly.fsx`): 3,642 stories, 55,003 pages, 34 refusals of this kind; 13 are now let through, 4 different lines. None strikes somebody the player did not name. Two are plain attacks; two ("raises her hammer to meet the charging scavenger") may only be getting ready, which is #317's question. 16 old runs and 3 old stories could not be read.
- **Labelled sets:** 105 saved refusals of this kind, 3 different lines, all rightly refused; none names the target, so all stay refused.
- **Replayed on the GPU** (`play.fsx four`, build `e90fe38e`): a fight with the person named began on 4 of 4. In Kaelen's and Silas's the model described them again and the fix gave the name; in Thistle's and Gammer Wen's the model kept the name this time, so those two do not test the fix.

**Not covered:** somebody only described (#478), a lower-case part of a name ("attacks tam"), harmful spells, class features, and a bystander struck during a fight. If the Interpreter and the attack question both wrongly aim at somebody whom the player names for another reason ("prepares to defend Kaelen"), the blow is let through; the strike question (#317) is what guards that.
