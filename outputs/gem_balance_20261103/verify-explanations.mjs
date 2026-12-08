import fs from 'node:fs/promises';
import {FileBlob,SpreadsheetFile} from '@oai/artifact-tool';
const dir='D:/ProjectLearn3D/bento/outputs/gem_balance_20261103';
const wb=await SpreadsheetFile.importXlsx(await FileBlob.load(`${dir}/explained-native.xlsx`));
wb.recalculate();
const s=wb.worksheets.getItem('Giai thich');
for(const [name,range] of [['intro','A1:E10'],['parameters','A136:E140'],['examples','A240:E246']]){const b=await wb.render({sheetName:'Giai thich',range,scale:1,format:'png'});await fs.writeFile(`${dir}/explain-${name}.png`,new Uint8Array(await b.arrayBuffer()));}
console.log((await wb.inspect({kind:'table',range:"'Tong quan'!A26:B30",tableMaxRows:5,tableMaxCols:2})).ndjson);
console.log((await wb.inspect({kind:'match',searchTerm:'#ERROR!|#REF!|#DIV/0!|#VALUE!|#NAME\\?|#NUM!',options:{useRegex:true,maxResults:10}})).ndjson);
