
## Run 13:38

| | Scenario | To | Said | Answers | s |
|---|---|---|---|---|---|
| PASS | Leo to the living room | Leo | go to the living room | walking to Apt-Living Leo at Apt-Living, expected Apt-Living | 30 |
| PASS | Anna to the studio | Anna | go to the studio | walking to Apt-Studio Anna at Apt-Studio, expected Apt-Studio | 23 |
| PASS | Leo to the entrance hall | Leo | walk to the entrance hall | walking to Apt-Hall Leo at Apt-Hall, expected Apt-Hall | 26 |
| PASS | Anna comes to me | Anna | come to the studio | walking to Apt-Studio / I am coming to the studio. Anna at Apt-Studio, expected Apt-Studio | 7 |
| PASS | Leo closes the front door | Leo | close the front door | walking to Apt-Hall / Apt-FrontDoor: done / The front door is now closed. FrontDoor is Closed, expected Closed | 27 |
| PASS | Leo opens the front door | Leo | open the front door | walking to Apt-Hall / Apt-FrontDoor: done / The front door is now open. FrontDoor is Open, expected Open | 14 |
| PASS | Anna closes the studio door | Anna | close the studio door | walking to Apt-Studio / Apt-StudioDoor: done / The studio door is now closed. StudioDoor is Closed, expected Closed | 26 |
| PASS | Anna opens the studio door | Anna | open the studio door | walking to Apt-Studio / Apt-StudioDoor: done / The studio door is now open. StudioDoor is Open, expected Open | 11 |

## Run 13:46

| | Scenario | To | Said | Answers | s |
|---|---|---|---|---|---|
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to Apt-Hall / Apt-FrontDoor: done / The front door is now closed. FrontDoor is Closed, expected Closed | 12 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to Apt-Studio / Let me go to the studio.  | 7 |
| PASS | Anna waits for the bell | Anna | when the bell rings, go to the front door and open it | All right: when the bell rings, I will go to the front door and open it.  | 30 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 25 |
| PASS | Anna hears the bell and opens | Anna | (the bell) | walking to Apt-Hall / Apt-FrontDoor: done  | 0 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to Apt-Hall / Apt-FrontDoor: done / The front door is now closed. FrontDoor is Closed, expected Closed | 13 |
| PASS | Anna to the living room (setup) | Anna | go to the living room | walking to Apt-Living  | 7 |
| PASS | Anna waits for a knock | Anna | if somebody knocks, open the front door | All right: when somebody knocks, I will open the front door.  | 17 |
| PASS | Leo knocks | Leo | knock at the door | knocking / The doorbell rings.  | 26 |
| PASS | Anna hears the knock and opens | Anna | (the knock) | walking to Apt-Hall / Apt-FrontDoor: done  | 0 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to Apt-Studio  | 7 |
| PASS | Anna tells me at the bell | Anna | when the bell rings, tell me | All right: when the bell rings, I will tell you.  | 20 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 14 |
| FAIL | Anna tells me the bell rang | Anna | (the bell) |   | 0 |
| PASS | Leo: impossible | Leo | fly to the moon | We can't fly to the moon yet. changed: [] | 31 |
| PASS | Leo: negation | Leo | don't open the door | The door remains closed. changed: [] | 18 |
| PASS | Leo: greeting | Leo | hello Leo, how are you? | I am fine, thank you. changed: [] | 19 |
| PASS | Anna: question | Anna | where are you? | I am in the MVS.  | 17 |
| PASS | Leo: two bells | Leo | ring the bell twice | ringing the bell / The doorbell is ringing.  | 18 |
| PASS | Leo: please, living room | Leo | Leo, could you please go to the living room? | walking to Apt-Living / I'll go to the living room now. Leo at Apt-Living, expected Apt-Living | 9 |
| PASS | Leo: back to the hall | Leo | go back to the hall | walking to Apt-Hall Leo at Apt-Hall, expected Apt-Hall | 7 |
| PASS | Anna: let in | Anna | let in whoever is at the front door | walking to Apt-Hall / Apt-FrontDoor: done / You may enter. FrontDoor is Open, expected Open | 35 |

## Run 13:58

| | Scenario | To | Said | Answers | s |
|---|---|---|---|---|---|
| PASS | Leo to the living room | Leo | go to the living room | walking to the living room Leo at Apt-Living, expected Apt-Living | 9 |
| PASS | Anna to the studio | Anna | go to the studio | walking to the studio Anna at Apt-Studio, expected Apt-Studio | 7 |
| PASS | Leo to the entrance hall | Leo | walk to the entrance hall | walking to the entrance hall Leo at Apt-Hall, expected Apt-Hall | 11 |
| PASS | Anna comes to me | Anna | come to the studio | walking to the studio / I am coming to the studio. Anna at Apt-Studio, expected Apt-Studio | 7 |
| PASS | Leo closes the front door | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 11 |
| PASS | Leo opens the front door | Leo | open the front door | walking to the entrance hall / the front door: open / The front door is now open. FrontDoor is Open, expected Open | 11 |
| PASS | Anna closes the studio door | Anna | close the studio door | walking to the studio / the studio door: closed / The studio door is now closed. StudioDoor is Closed, expected Closed | 11 |
| PASS | Anna opens the studio door | Anna | open the studio door | walking to the studio / the studio door: open / The studio door is now open. StudioDoor is Open, expected Open | 11 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 11 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to the studio / Let me go to the studio.  | 7 |
| PASS | Anna waits for the bell | Anna | when the bell rings, go to the front door and open it | All right: when the bell rings, I will go to the front door and open it.  | 30 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 10 |
| PASS | Anna hears the bell and opens | Anna | (the bell) | walking to the entrance hall / the front door: open  | 0 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 12 |
| PASS | Anna to the living room (setup) | Anna | go to the living room | walking to the living room  | 7 |
| PASS | Anna waits for a knock | Anna | if somebody knocks, open the front door | All right: when somebody knocks, I will open the front door.  | 15 |
| PASS | Leo knocks | Leo | knock at the door | knocking / The doorbell rings.  | 11 |
| PASS | Anna hears the knock and opens | Anna | (the knock) | walking to the entrance hall / the front door: open  | 0 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to the studio  | 7 |
| PASS | Anna tells me at the bell | Anna | when the bell rings, tell me | All right: when the bell rings, I will tell you.  | 20 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 14 |
| FAIL | Anna tells me the bell rang | Anna | (the bell) |   | 0 |
| PASS | Leo: impossible | Leo | fly to the moon | We can't fly to the moon yet. changed: [] | 19 |
| PASS | Leo: negation | Leo | don't open the door | The door remains closed. changed: [] | 19 |
| PASS | Leo: greeting | Leo | hello Leo, how are you? | I am fine, thank you. changed: [] | 19 |
| PASS | Anna: question | Anna | where are you? | I am in the MVS.  | 17 |
| PASS | Leo: two bells | Leo | ring the bell twice | ringing the bell / The doorbell is ringing.  | 18 |
| PASS | Leo: please, living room | Leo | Leo, could you please go to the living room? | walking to the living room Leo at Apt-Living, expected Apt-Living | 9 |
| PASS | Leo: back to the hall | Leo | go back to the hall | walking to the entrance hall Leo at Apt-Hall, expected Apt-Hall | 6 |
| PASS | Anna: let in | Anna | let in whoever is at the front door | walking to the entrance hall / the front door: open / You may enter. FrontDoor is Open, expected Open | 28 |

## Run 14:10

| | Scenario | To | Said | Answers | s |
|---|---|---|---|---|---|
| PASS | Leo to the living room | Leo | go to the living room | walking to the living room Leo at Apt-Living, expected Apt-Living | 18 |
| PASS | Anna to the studio | Anna | go to the studio | walking to the studio Anna at Apt-Studio, expected Apt-Studio | 16 |
| PASS | Leo to the entrance hall | Leo | walk to the entrance hall | walking to the entrance hall Leo at Apt-Hall, expected Apt-Hall | 21 |
| PASS | Anna comes to me | Anna | come to the studio | walking to the studio / I am coming to the studio. Anna at Apt-Studio, expected Apt-Studio | 6 |
| PASS | Leo closes the front door | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 20 |
| PASS | Leo opens the front door | Leo | open the front door | walking to the entrance hall / the front door: open / The front door is now open. FrontDoor is Open, expected Open | 9 |
| PASS | Anna closes the studio door | Anna | close the studio door | walking to the studio / the studio door: closed / The studio door is now closed. StudioDoor is Closed, expected Closed | 19 |
| PASS | Anna opens the studio door | Anna | open the studio door | walking to the studio / the studio door: open / The studio door is now open. StudioDoor is Open, expected Open | 9 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 10 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to the studio / Let me go to the studio.  | 6 |
| PASS | Anna waits for the bell | Anna | when the bell rings, go to the front door and open it | All right: when the bell rings, I will go to the front door and open it.  | 22 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 18 |
| FAIL | Anna hears the bell and opens | Anna | (the bell) | walking to the entrance hall world {'sounds': 1, 'Anna': 'Apt-Hall', 'LivingDoor': 'Open', 'StudioDoor': 'Open', 'Leo': 'Apt-Hall', 'LeonardoChiariglione': 'Apt-Studio-S1', 'FrontDoor': 'Closed'} | 0 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 13 |
| PASS | Anna to the living room (setup) | Anna | go to the living room | walking to the living room  | 6 |
| PASS | Anna waits for a knock | Anna | if somebody knocks, open the front door | All right: when somebody knocks, I will open the front door.  | 14 |
| PASS | Leo knocks | Leo | knock at the door | knocking / Knock, knock!  | 19 |
| FAIL | Anna hears the knock and opens | Anna | (the knock) | walking to the entrance hall world {'sounds': 2, 'Anna': 'Apt-Hall', 'LivingDoor': 'Open', 'StudioDoor': 'Open', 'Leo': 'Apt-Hall', 'LeonardoChiariglione': 'Apt-Studio-S1', 'FrontDoor': 'Closed'} | 0 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to the studio  | 8 |
| PASS | Anna tells me at the bell | Anna | when the bell rings, tell me | All right: when the bell rings, I will tell you.  | 20 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 9 |
| PASS | Anna tells me the bell rang | Anna | (the bell) | The bell rings.  | 0 |
| PASS | Leo: impossible | Leo | fly to the moon | We can't fly to the moon yet. changed: [] | 30 |
| PASS | Leo: negation | Leo | don't open the door | The door remains closed. changed: [] | 18 |
| PASS | Leo: greeting | Leo | hello Leo, how are you? | I am fine, thank you. changed: [] | 20 |
| PASS | Anna: question | Anna | where are you? | I am in the MVS.  | 19 |
| PASS | Leo: two bells | Leo | ring the bell twice | ringing the bell / The doorbell is ringing.  | 9 |
| PASS | Leo: please, living room | Leo | Leo, could you please go to the living room? | walking to the living room Leo at Apt-Living, expected Apt-Living | 10 |
| PASS | Leo: back to the hall | Leo | go back to the hall | walking to the entrance hall Leo at Apt-Hall, expected Apt-Hall | 6 |
| PASS | Anna: let in | Anna | let in whoever is at the front door | walking to the entrance hall / the front door: open / Please, let them in. FrontDoor is Open, expected Open | 23 |

## Run 14:28

| | Scenario | To | Said | Answers | s |
|---|---|---|---|---|---|
| PASS | Leo to the living room | Leo | go to the living room | walking to the living room Leo at Apt-Living, expected Apt-Living | 25 |
| PASS | Anna to the studio | Anna | go to the studio | walking to the studio Anna at Apt-Studio, expected Apt-Studio | 22 |
| PASS | Leo to the entrance hall | Leo | walk to the entrance hall | walking to the entrance hall Leo at Apt-Hall, expected Apt-Hall | 24 |
| PASS | Anna comes to me | Anna | come to the studio | walking to the studio / I am coming to the studio. Anna at Apt-Studio, expected Apt-Studio | 7 |
| PASS | Leo closes the front door | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 24 |
| PASS | Leo opens the front door | Leo | open the front door | walking to the entrance hall / the front door: open / The front door is now open. FrontDoor is Open, expected Open | 11 |
| PASS | Anna closes the studio door | Anna | close the studio door | walking to the studio / the studio door: closed / The studio door is now closed. StudioDoor is Closed, expected Closed | 26 |
| PASS | Anna opens the studio door | Anna | open the studio door | walking to the studio / the studio door: open / The studio door is now open. StudioDoor is Open, expected Open | 11 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 9 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to the studio / Let me go to the studio.  | 7 |
| PASS | Anna waits for the bell | Anna | when the bell rings, go to the front door and open it | All right: when the bell rings, I will go to the front door and open it.  | 34 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 25 |
| PASS | Anna hears the bell and opens | Anna | (the bell) | walking to the entrance hall / the front door: open  | 0 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 12 |
| PASS | Anna to the living room (setup) | Anna | go to the living room | walking to the living room  | 7 |
| PASS | Anna waits for a knock | Anna | if somebody knocks, open the front door | All right: when somebody knocks, I will open the front door.  | 18 |
| PASS | Leo knocks | Leo | knock at the door | knocking / Knock, knock!  | 26 |
| PASS | Anna hears the knock and opens | Anna | (the knock) | walking to the entrance hall / the front door: open  | 0 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to the studio  | 7 |
| PASS | Anna tells me at the bell | Anna | when the bell rings, tell me | All right: when the bell rings, I will tell you.  | 28 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 11 |
| PASS | Anna tells me the bell rang | Anna | (the bell) | The bell rings.  | 0 |
| PASS | Leo: impossible | Leo | fly to the moon | We can't fly to the moon yet. changed: [] | 38 |
| PASS | Leo: negation | Leo | don't open the door | The door remains closed. changed: [] | 21 |
| PASS | Leo: greeting | Leo | hello Leo, how are you? | I am fine, thank you. changed: [] | 21 |
| PASS | Anna: question | Anna | where are you? | I am in the entrance hall of the Apartment.  | 19 |
| PASS | Leo: two bells | Leo | ring the bell twice | ringing the bell / The doorbell is ringing.  | 10 |
| PASS | Leo: please, living room | Leo | Leo, could you please go to the living room? | walking to the living room / I am going to the living room now. Leo at Apt-Living, expected Apt-Living | 12 |
| PASS | Leo: back to the hall | Leo | go back to the hall | walking to the entrance hall Leo at Apt-Hall, expected Apt-Hall | 7 |
| PASS | Anna: let in | Anna | let in whoever is at the front door | walking to the entrance hall / the front door: open / Please, come in. FrontDoor is Open, expected Open | 26 |

## Run 14:46

| | Scenario | To | Said | Answers | s |
|---|---|---|---|---|---|
| PASS | Leo to the living room | Leo | go to the living room | walking to the living room Leo at Apt-Living, expected Apt-Living | 6 |
| PASS | Anna to the studio | Anna | go to the studio | walking to the studio Anna at Apt-Studio, expected Apt-Studio | 16 |
| PASS | Leo to the entrance hall | Leo | walk to the entrance hall | walking to the entrance hall Leo at Apt-Hall, expected Apt-Hall | 18 |
| PASS | Anna comes to me | Anna | come to the studio | walking to the studio / I am coming to the studio. Anna at Apt-Studio, expected Apt-Studio | 6 |
| PASS | Leo closes the front door | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 19 |
| PASS | Leo opens the front door | Leo | open the front door | walking to the entrance hall / the front door: open / The front door is now open. FrontDoor is Open, expected Open | 9 |
| PASS | Anna closes the studio door | Anna | close the studio door | walking to the studio / the studio door: closed / The studio door is now closed. StudioDoor is Closed, expected Closed | 20 |
| PASS | Anna opens the studio door | Anna | open the studio door | walking to the studio / the studio door: open / The studio door is now open. StudioDoor is Open, expected Open | 10 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 8 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to the studio / Let me go to the studio.  | 7 |
| PASS | Anna waits for the bell | Anna | when the bell rings, go to the front door and open it | All right: when the bell rings, I will go to the front door and open it.  | 34 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 22 |
| PASS | Anna hears the bell and opens | Anna | (the bell) | walking to the entrance hall / the front door: open  | 0 |
| PASS | Leo closes the front door (setup) | Leo | close the front door | walking to the entrance hall / the front door: closed / The front door is now closed. FrontDoor is Closed, expected Closed | 10 |
| PASS | Anna to the living room (setup) | Anna | go to the living room | walking to the living room  | 7 |
| PASS | Anna waits for a knock | Anna | if somebody knocks, open the front door | All right: when somebody knocks, I will open the front door.  | 18 |
| PASS | Leo knocks | Leo | knock at the door | knocking / Knock, knock!  | 28 |
| PASS | Anna hears the knock and opens | Anna | (the knock) | walking to the entrance hall / the front door: open  | 0 |
| PASS | Anna to the studio (setup) | Anna | go to the studio | walking to the studio  | 7 |
| PASS | Anna tells me at the bell | Anna | when the bell rings, tell me | All right: when the bell rings, I will tell you.  | 29 |
| PASS | Leo rings the bell | Leo | ring the bell | ringing the bell / The doorbell is ringing.  | 11 |
| PASS | Anna tells me the bell rang | Anna | (the bell) | The bell rings.  | 0 |
| PASS | Leo: impossible | Leo | fly to the moon | We can't fly to the moon yet. changed: [] | 22 |
| PASS | Leo: negation | Leo | don't open the door | The door remains closed. changed: [] | 19 |
| PASS | Leo: greeting | Leo | hello Leo, how are you? | I am fine, thank you. changed: [] | 21 |
| PASS | Anna: question | Anna | where are you? | I am in the MVS.  | 17 |
| PASS | Leo: two bells | Leo | ring the bell twice | ringing the bell / The doorbell is ringing.  | 8 |
| PASS | Leo: please, living room | Leo | Leo, could you please go to the living room? | walking to the living room Leo at Apt-Living, expected Apt-Living | 9 |
| PASS | Leo: back to the hall | Leo | go back to the hall | walking to the entrance hall Leo at Apt-Hall, expected Apt-Hall | 6 |
| PASS | Anna: let in | Anna | let in whoever is at the front door | walking to the entrance hall / the front door: open / Please, come in. FrontDoor is Open, expected Open | 22 |
