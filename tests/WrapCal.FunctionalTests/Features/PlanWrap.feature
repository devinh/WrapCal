@functional
Feature: Wrap planning

  The calculator: enter a roll and boxes, get a cut plan and a paper layout. Every
  scenario states the roll and boxes it uses, so the expected results can be checked
  against them without knowing what the page defaults to.

  Scenario: The page opens ready to type the roll width
    Given the plan page
    Then the roll width field should have focus

  Scenario: Plan a single box
    Given a roll 30 in wide with an overlap of 0.5
    And a box "Book" measuring 8 by 6 by 2
    When I plan the wrap
    Then I should see a cut plan
    And I should see the paper layout

  Scenario: Plan three boxes
    Given a roll 30 in wide with an overlap of 0.5
    And a box "Book" measuring 8 by 6 by 2
    And a box "Mug" measuring 5 by 5 by 5
    And a box "Shirt" measuring 12 by 9 by 2
    When I plan the wrap
    Then I should see a cut plan with 3 sections

  Scenario: A box too big for the roll is rejected
    Given a roll 30 in wide with an overlap of 0.5
    And a box "Huge" measuring 500 by 500 by 500
    When I plan the wrap
    Then I should see an error
    And the plan should be marked out of date

  Scenario: A box with an impossible dimension is stopped before planning
    Given a roll 30 in wide with an overlap of 0.5
    And a box "Flat" measuring 0 by 6 by 1.5
    When I try to plan the wrap
    Then I should see a validation message about the length
    And the plan should be marked out of date

  Scenario: A length field drops characters a length cannot hold
    Given the plan page
    When I type "4` 1/8" into the box length
    Then the box length field should read "4 1/8"

  Scenario: A stray character is dropped even when the number stays the same
    Given the plan page
    When I note the plan's input revision
    And I type "`" at the end of the box length
    Then the box length field should read "9"
    And the plan's input revision should be unchanged
    When I type "`" into the roll width
    Then the roll width field should read "30"
    And the plan's input revision should be unchanged

  Scenario: Adding a box focuses its name field
    Given the plan page
    When I add a box
    Then the plan page should have 2 box rows
    And the new box's name field should have focus

  Scenario: Tabbing past the last row's remove button adds a box
    Given the plan page
    When I add a box
    And I tab from the last box's remove button
    Then the plan page should have 3 box rows
    And the new box's name field should have focus

  Scenario: Shift-tabbing off the last remove button does not add a box
    Given the plan page
    When I add a box
    And I shift-tab from the last box's remove button
    Then the last box's height field should have focus
    And the plan page should have 2 box rows

  Scenario: Clicking away from the last remove button does not add a box
    Given the plan page
    When I add a box
    And I focus the last box's remove button and click the first box's name field
    Then the first box's name field should have focus
    And the plan page should have 2 box rows

  Scenario: The cut dimensions flip when the roll runs sideways
    Given a roll 30 in wide with an overlap of 0.5
    And a box "Box" measuring 8 by 4 by 2
    When I plan the wrap
    Then the cut label should say "12 1/2 × 10 1/2 in"
    When I set the roll orientation to Left
    Then the cut label should say "10 1/2 × 12 1/2 in"

  Scenario: A roll too narrow to use is reported on its own field
    Given a roll 0.5 cm wide with an overlap of 0.5
    And a box "Book" measuring 8 by 6 by 2
    When I try to plan the wrap
    Then I should see a validation message about the roll
    And the plan should be marked out of date

  Scenario: An overlap margin outside its range is reported on its own field
    Given a roll 30 cm wide with an overlap of 200
    And a box "Book" measuring 8 by 6 by 2
    When I try to plan the wrap
    Then I should see a validation message about the overlap
    And the plan should be marked out of date

  Scenario: Two wrong fields report both problems
    Given a roll 0.5 cm wide with an overlap of 0.5
    And a box "Book" measuring 0 by 6 by 2
    When I try to plan the wrap
    Then I should see a validation message about the roll
    And I should see a validation message about the length
    And the plan should be marked out of date

  Scenario: Correcting a rejected field lets the plan through
    Given a roll 30 cm wide with an overlap of 0.5
    And a box "Book" measuring 0 by 6 by 2
    When I try to plan the wrap
    Then I should see a validation message about the length
    When I set the length to 8
    And I plan the wrap
    Then I should see a cut plan
    And I should see the paper layout

  Scenario: Values exactly on the lower limits are accepted
    Given a roll 1 cm wide with an overlap of 0
    And a box "Tiny" measuring 0.1 by 0.1 by 0.1
    When I plan the wrap
    Then I should see a cut plan

  Scenario: Values exactly on the upper limits are accepted
    Given a roll 1000 cm wide with an overlap of 100
    And a box "Plank" measuring 1000 by 2 by 2
    When I plan the wrap
    Then I should see a cut plan

  Scenario: Results follow the selected units
    Given a roll 50 cm wide with an overlap of 0.5
    And a box "Book" measuring 20 by 15 by 4
    When I plan the wrap
    Then the results should be reported in "cm"

  Scenario: Removing a box removes its cut
    Given a roll 30 in wide with an overlap of 0.5
    And a box "Book" measuring 8 by 6 by 2
    And a box "Mug" measuring 5 by 5 by 5
    When I remove the last box
    And I plan the wrap
    Then I should see a cut plan with 1 section

  Scenario Outline: The roll orientation can point each way
    Given a roll 30 in wide with an overlap of 0.5
    And a box "Book" measuring 8 by 6 by 2
    When I plan the wrap
    And I set the roll orientation to <direction>
    Then the paper layout should say the roll continues past the <edge> edge
    And the cut plan should say the roll continues past the <edge> edge from the <corner> corner

    Examples:
      | direction  | edge   | corner       |
      | Top        | top    | Bottom-Left  |
      | Bottom     | bottom | Top-Left     |
      | Right      | right  | Bottom-Left  |
      | Left       | left   | Bottom-Right |
