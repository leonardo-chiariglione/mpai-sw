r"""N-69 (2026-12-03): the scenario of the request, said to the real ASM window on a Controller of its own (never the person's storage):
"set the absorption of the walls to 0.4", "call the acoustic profile Hall", "list my acoustic profiles", a new scene, "apply the acoustic profile Hall", "show the room acoustics";
then the Controller is started again on the same storage and "list my acoustic profiles" is said again. The dumps go to route\n69-*.dump.txt.
    python -I n69_profile_scenario.py"""
import os, subprocess, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import run_isolated as ri
import run_groups as rg

HERE = rg.HERE
FIRST = rg.SETUP + ['say set the absorption of the walls to 0.4', 'wait 2', 'say call the acoustic profile Hall', 'wait 2', 'say list my acoustic profiles', 'wait 2',
         'say start a new scene called Second', 'wait 2', 'say apply the acoustic profile Hall', 'wait 2', 'say show the acoustic profile', 'wait 2',
         'say call the acoustic profile Hall', 'wait 2', 'say delete the acoustic profile Hall', 'wait 2']
AGAIN = ['mode text', 'say list my acoustic profiles', 'wait 2']     # a new window deletes the scenes not saved (Second was not): the profiles stay

def main():
    tag = time.strftime('n69-%Y%m%d-%H%M')
    for part, lines in (('a', FIRST), ('b', AGAIN)):
        script = os.path.join(HERE, 'route', f'{tag}-{part}.txt')
        open(script, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
        p = ri.start_controller(tag)                    # the same storage folder for both parts: what is kept outlives the Controller
        try:
            subprocess.run([rg.UA, '--controller', ri.URL, '--script', script], cwd=rg.ROOT, timeout=900)
        finally:
            ri.stop_controller(p)
        print(part, 'dump:', script + '.dump.txt')

if __name__ == '__main__':
    main()
