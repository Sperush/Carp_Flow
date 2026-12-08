import yaml
import sys

def parse_yaml(file_path):
    # Quick string parsing to find components of a GameObject
    with open(file_path, 'r', encoding='utf-8') as f:
        content = f.read()

    docs = content.split('--- !u!')
    game_objects = {}
    components = {}

    for doc in docs:
        if not doc.strip():
            continue
        class_id = doc.split(' ', 1)[0]
        if class_id == '1': # GameObject
            lines = doc.splitlines()
            go_id = lines[0].split('&')[1].strip()
            name = ""
            comps = []
            for line in lines:
                if 'm_Name:' in line:
                    name = line.split('m_Name:')[1].strip()
                if '- component: {fileID:' in line:
                    comp_id = line.split('{fileID:')[1].split('}')[0].strip()
                    comps.append(comp_id)
            game_objects[go_id] = {'name': name, 'components': comps}
        else:
            lines = doc.splitlines()
            if len(lines) > 0 and '&' in lines[0]:
                comp_id = lines[0].split('&')[1].strip()
                type_name = lines[1].strip().replace(':', '')
                components[comp_id] = type_name

    for go_id, data in game_objects.items():
        if data['name'] in ['Sperush', 'Zego', 'Logo', 'Pgame']:
            print(f"GameObject: {data['name']} (ID: {go_id})")
            for comp_id in data['components']:
                comp_type = components.get(comp_id, 'Unknown')
                print(f"  - {comp_type} (ID: {comp_id})")

if __name__ == "__main__":
    parse_yaml(sys.argv[1])
