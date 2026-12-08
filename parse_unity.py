import yaml
import sys
import re

def parse_unity_scene(file_path):
    # This is a very simplified parser, just to extract GameObjects and their components
    # We will search the file manually as text
    with open(file_path, 'r', encoding='utf-8') as f:
        content = f.read()
    
    # Let's find "m_Name: Pgame_logo"
    lines = content.splitlines()
    for i, line in enumerate(lines):
        if 'm_Name: Sperush' in line or 'm_Name: Zego' in line or 'm_Name: Pgame' in line:
            print(f"Line {i}: {line.strip()}")
            
if __name__ == "__main__":
    parse_unity_scene(sys.argv[1])
