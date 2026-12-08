import fs from 'node:fs/promises';
import {Workbook,SpreadsheetFile,FileBlob} from '@oai/artifact-tool';
const dir='D:/ProjectLearn3D/bento/outputs/gem_balance_20261103';
const w=await SpreadsheetFile.importXlsx(await FileBlob.load(`${dir}/native-roundtrip.xlsx`));
w.recalculate();
console.log((await w.inspect({kind:'match',searchTerm:'#ERROR!|#REF!|#DIV/0!|#VALUE!|#NAME\\?|#NUM!|#N/A',options:{useRegex:true,maxResults:30}})).ndjson);
console.log((await w.inspect({kind:'table',range:"'Tong quan'!A26:B32",tableMaxRows:7,tableMaxCols:2})).ndjson);
for(const [sheetName,range] of [['Tong quan','A25:F32'],['Tham so','A5:H13'],['Mo phong 30 ngay','A5:I14'],['Dong tien','A5:N12'],['Phan thuong','A5:J13'],['Hanh vi','A5:F17'],['Ca va chuc phuc','A5:L14'],['Du lieu man','A118:D125'],['Huong dan','A19:B21']]){const img=await w.render({sheetName,range,scale:1.1,format:'png'});await fs.writeFile(`${dir}/native-${sheetName}.png`,new Uint8Array(await img.arrayBuffer()));}
if(Math.abs(w.worksheets.getItem('Tong quan').getRange('B28').values[0][0]-1014)>0.001)throw new Error('Native result mismatch');
