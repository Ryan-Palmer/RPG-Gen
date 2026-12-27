/// What code says above a page of a hurt that a hero still carries (#528, docs/design/bad-wounds.md section 8). Each is a
/// feeling and nothing else, and true whatever the page is: they may walk, talk, sit or hide, by day or night. So none names
/// a place on the body, tells a deed, a wish or a thought, or says that it is worse or better; none has a pronoun.
///
/// Slots: {who} the hero's name; {hurt} "wound", "bruises" or "burns", so no verb beside it may be "was" or "were".
module RPGGen.Core.Tables.Wounds

let hurt =
    [ "The {hurt} still hurt {who}."
      "{who} was still in pain."
      "The {hurt} gave {who} no peace."
      "The pain of the {hurt} had not left {who}."
      "{who} still ached from the {hurt}."
      "The {hurt} had taken a lot out of {who}."
      "Under everything else, {who} still felt the {hurt}."
      "The pain came and went, but it did not leave {who} alone."
      "{who} was badly hurt, and felt it."
      "For {who}, the {hurt} had not stopped hurting."
      "The {hurt} had not let go of {who} yet."
      "There was no forgetting the {hurt} for {who}."
      "{who} was a long way from well."
      "{who} was sore from the {hurt}, and weak."
      "A steady pain had settled in {who}, and it stayed."
      "Even now, the {hurt} hurt {who}." ]

/// After cold, poison and the like, which leave no wound to speak of.
let ill =
    [ "{who} still felt weak and ill."
      "The strength had not come back to {who}."
      "A weakness had settled in {who}, and it stayed."
      "{who} still felt drained."
      "Under everything else, {who} still felt faint."
      "There was little strength left in {who}."
      "{who} was a long way from well."
      "The weakness had not left {who}." ]
