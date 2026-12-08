import fs from 'node:fs/promises';
import {Workbook,SpreadsheetFile} from '@oai/artifact-tool';
const wb=Workbook.create();
const out=wb.worksheets.add('Can bang'); const p=wb.worksheets.add('Truoc sau'); const spin=wb.worksheets.add('Lucky Spin');
const dir='D:/ProjectLearn3D/bento/outputs/gem_balance_20261103';
function v(s,c,x){s.getRange(c).values=[[x]]} function f(s,c,x){s.getRange(c).formulas=[[x]]}
function table(s,row,data){s.getRange(`A${row}`).write(data);s.getRange(`A${row}:F${row}`).format={fill:'#233B59',font:{bold:true,color:'#FFFFFF'}}}
for(const s of [out,p,spin]){s.showGridLines=false;s.getRange('A1:F90').format.font={name:'Arial',size:11};s.getRange('A1:F90').format.rowHeight=24;s.getRange('A1:A90').format.columnWidth=38;s.getRange('B1:E90').format.columnWidth=19;s.getRange('F1:F90').format.columnWidth=75;s.getRange('B1:E90').setNumberFormat('#,##0.00');s.freezePanes.freezeRows(5)}
v(out,'A2','CÂN BẰNG GEM — BẢN ĐỀ XUẤT');v(out,'A3','Chưa đọc được 2 tài liệu Google. Số cũ lấy từ asset/code, chưa xác nhận runtime/Remote Config.');
v(out,'A4','Ô vàng: giả định chỉnh được. Mô hình kỳ vọng, chưa có telemetry.');
table(p,5,[['Thông số','Hiện tại','Đề xuất','Đơn vị','Chênh lệch','Nguồn / lý do'],
['Gem khởi đầu',200,200,'gem',null,'EconomyConfig.asset'],
['Thắng Normal',50,30,'gem',null,'EconomyConfig.asset; giảm nguồn lặp lại'],
['Thắng Hard',100,60,'gem',null,'EconomyConfig.asset; level có thể override'],
['Thắng Super Hard',150,90,'gem',null,'EconomyConfig.asset'],
['Thắng Bonus',150,90,'gem',null,'EconomyConfig.asset'],
['Dragon Storm',100,100,'gem / 1',null,'BoosterConfig.asset và ShopCatalog.asset'],
['Rainbow Fish booster',120,120,'gem / 1',null,'BoosterConfig.asset và ShopCatalog.asset'],
['Vortex',150,150,'gem / 1',null,'BoosterConfig.asset và ShopCatalog.asset'],
['Silver Chest giá',300,300,'gem',null,'ShopCatalog.asset; giữ 3 booster, thêm 30 gem'],
['Silver Chest gem trả lại',0,30,'gem',null,'ShopCatalog.asset; hiện chỉ 3 booster'],
['Bronze Chest gem',50,30,'gem',null,'ShopCatalog.asset; kèm 1 Dragon Storm; tối đa 3 ads/ngày'],
['Daily task số task',4,4,'task',null,'DailyTaskConfig.asset'],
['Daily task xác suất gem',5/7,0.5,'tỷ lệ',null,'Hiện chọn 4/7 template không lặp; đề xuất random reward'],
['Gem khi task ra gem',72,40,'gem',null,'Trung bình 60,80,70,100,50 của 5 template gem'],
['Thưởng đủ 4 task',200,40,'gem',null,'DailyTaskConfig.asset; giảm nguồn gem cố định'],
['Daily gift xác suất gem',1,0.5,'tỷ lệ',null,'Hiện cố định 30 gem; còn lại đề xuất 1 booster'],
['Daily gift nếu ra gem',30,40,'gem',null,'ShopCatalog.asset'],
['Gói tháng mỗi ngày',100,100,'gem',null,'dragonPassDaily; cần kiểm tra thời hạn/claim'],
['Chúc phúc xác suất',null,0.5,'tỷ lệ',null,'Theo yêu cầu; hiện từng fish có graftingRate'],
['Chúc phúc phí mẫu',20,60,'gem/lần',null,'Mẫu fish cơ bản; hiện fish khác có phí khác'],
['Chúc phúc thưởng mẫu',20,30,'gem/thành công',null,'FishCollectionConfig.asset; chỉ claim một lần mỗi fish'],
['Hồi sinh lần 1',null,150,'gem',null,'Đề xuất mới; code hiện Play On qua quảng cáo'],
['Hồi sinh lần 2',null,250,'gem',null,'Đề xuất mới; tối đa 2/lượt màn'],
['Spin mua gem',null,100,'gem',null,'LuckySpinService hiện chỉ free/ad; đề xuất tối đa 3/ngày']]);
for(let r=6;r<=30;r++)if(r!==25&&r!==28&&r!==29&&r!==30)f(p,`E${r}`,`=IF(B${r}="","n.a.",C${r}-B${r})`);
p.getRange('C6:C30').format.fill='#FFF2CC';for(const r of [19,22,25])p.getRange(`B${r}:C${r}`).setNumberFormat('0.0%');
v(p,'A33','Tài liệu Google chưa truy cập');v(p,'F34','https://docs.google.com/spreadsheets/d/1L8HsrjSYbSjsjDgPcVwfCBt493Ado3BHqTNjza1nHQY/edit');v(p,'F35','https://docs.google.com/document/d/1KiSJ10eK4obx5suYo14YrmAYvaryGsgA0J9qkuK9TQU/edit');
table(spin,5,[['Ô','Thưởng đề xuất','Số lượng','Trọng số','Xác suất','Ghi chú'],['Gem 1','Gem',20,30,null,'4 ô gem + 3 booster + 1 cá hiếm'],['Gem 2','Gem',40,25,null,'Trọng số không bằng nhau'],['Gem 3','Gem',80,10,null,''],['Gem 4','Gem',150,4,null,''],['Booster 1','Dragon Storm',1,12,null,'Giá trị vật phẩm không cộng vào ví gem'],['Booster 2','Rainbow Fish',1,10,null,'Booster khác cá cầu vồng hiếm'],['Booster 3','Vortex',1,8,null,''],['Cá hiếm','Rainbow collectible',1,1,null,'Cần reward type/logic riêng trong project']]);
for(let r=6;r<=13;r++)f(spin,`E${r}`,`=D${r}/SUM($D$6:$D$13)`);
spin.getRange('E6:E13').setNumberFormat('0.0%');spin.getRange('C6:D13').format.fill='#FFF2CC';v(spin,'A16','Gem kỳ vọng / spin');f(spin,'C16','=SUMPRODUCT(C6:C9,E6:E9)');v(spin,'A17','Booster kỳ vọng / spin');f(spin,'C17','=SUMPRODUCT(C10:C12,E10:E12)');v(spin,'A18','Net gem / spin mua');f(spin,'C18',"=C16-'Truoc sau'!C30");v(spin,'A19','Hiện tại gem / spin');f(spin,'C19','=(50*30+100*20+30*35+200*8+80*25)/(30+15+20+12+35+10+8+25)');v(spin,'F19','LuckySpinConfig.asset: 5 gem + 3 booster, tổng weight 155');v(spin,'A20','Số spin kỳ vọng để ra cá');f(spin,'C20','=1/E13');v(spin,'F20','1%/spin: kỳ vọng 100 spin, không bảo đảm nhận ở spin thứ 100');
table(out,5,[['Kết quả đề xuất','Gem/ngày','Gem/30 ngày','Đơn vị',null,'Diễn giải']]);
table(out,16,[['Hành vi giả định','Giá trị','Đơn vị',null,null,'Điều chỉnh theo telemetry khi có'],['Thắng Normal/ngày',6,'màn'],['Thắng Hard/ngày',1,'màn'],['Thắng Super Hard/ngày',0,'màn'],['Thắng Bonus/ngày',0,'màn'],['Task nhận/ngày',4,'task'],['Nhận bonus đủ task',1,'lần/ngày'],['Daily gift nhận',1,'lần/ngày'],['Bronze Chest ads',1,'lần/ngày'],['Spin free + ads',1,'lần/ngày'],['Spin mua',0,'lần/ngày'],['Chúc phúc thử',1,'lần/ngày'],['Hồi sinh lần 1',0.5,'lần/ngày'],['Hồi sinh lần 2',0,'lần/ngày'],['Mua Dragon Storm',0.5,'cái/ngày'],['Mua Rainbow booster',0.3,'cái/ngày'],['Mua Vortex',0.2,'cái/ngày'],['Mua Silver Chest',0.1,'rương/ngày'],['Có gói tháng',0,'0 hoặc 1']]);
out.getRange('B17:B34').format.fill='#FFF2CC';out.getRange('B34').dataValidation={rule:{type:'list',values:['0','1']}};
v(out,'A6','Thu từ qua màn');f(out,'B6',"=SUMPRODUCT(B17:B20,'Truoc sau'!C7:C10)");
v(out,'A7','Thu task + bonus + gift');f(out,'B7',"=B21*'Truoc sau'!C19*'Truoc sau'!C20+B22*'Truoc sau'!C21+B23*'Truoc sau'!C22*'Truoc sau'!C23");
v(out,'A8','Thu chest + spin + chúc phúc');f(out,'B8',"=B24*'Truoc sau'!C16+B33*'Truoc sau'!C15+(B25+B26)*'Lucky Spin'!C16+B27*'Truoc sau'!C25*'Truoc sau'!C27");
v(out,'A9','Thu gói tháng');f(out,'B9',"=B34*'Truoc sau'!C24");v(out,'A10','Tổng thu');f(out,'B10','=SUM(B6:B9)');
v(out,'A11','Chi hồi sinh + chúc phúc');f(out,'B11',"=B28*'Truoc sau'!C28+B29*'Truoc sau'!C29+B27*'Truoc sau'!C26");v(out,'A12','Chi booster + chest + spin');f(out,'B12',"=B30*'Truoc sau'!C11+B31*'Truoc sau'!C12+B32*'Truoc sau'!C13+B33*'Truoc sau'!C14+B26*'Truoc sau'!C30");v(out,'A13','Net gem');f(out,'B13','=B10-SUM(B11:B12)');
for(let r=6;r<=13;r++)f(out,`C${r}`,`=B${r}*30`);v(out,'A14','Ví kỳ vọng cuối 30 ngày');f(out,'C14',"='Truoc sau'!C6+C13");v(out,'F14','Nếu âm: nhu cầu chi không khả thi; chưa tự giới hạn theo số dư.');
v(out,'A37','Chúc phúc: phí net / thành công');f(out,'B37',"='Truoc sau'!C26/'Truoc sau'!C25-'Truoc sau'!C27");v(out,'F37','Kỳ vọng thử đến khi thành công; 50% cần trung bình 2 lần.');v(out,'A38','Ngưỡng thưởng hòa vốn');f(out,'B38',"='Truoc sau'!C26/'Truoc sau'!C25");v(out,'F38','Thưởng thấp hơn ngưỡng để tránh nguồn gem từ chúc phúc.');
v(out,'A41','Giới hạn và cách dùng');v(out,'F42','Mô hình một ngày điển hình; x30 là nhịp ổn định, chưa mô phỏng tiến độ cá.');v(out,'F43','Chúc phúc thành công chỉ tính khi cá đủ điều kiện và thưởng chưa claim.');v(out,'F44','Booster miễn phí từ spin/task/gift/chest phải giảm nhu cầu mua khi playtest.');v(out,'F45','Chưa tính IAP gem pack, quà mở khóa booster và thưởng một lần khác.');v(out,'F46','Mục tiêu thử nghiệm: F2P chủ động đủ 1 revive + một phần booster/ngày.');v(out,'F47','Theo dõi D1/D7/D30: thu/chi, số dư median, hết gem, dùng booster, win rate.');
out.getRange('B13:C14').format.fill='#E8EEF5';out.getRange('B13:C14').conditionalFormats.add('cellIs',{operator:'lessThan',formula:0,format:{fill:'#FCE4D6',font:{color:'#9C0006'}}});
for(const s of [out,p,spin])s.getRange('A2').format.font={size:16,bold:true};
v(out,'A3','Đối chiếu roadmap 120 màn, GDD và cấu hình project ngày 03/11/2026.');
v(out,'F42','x30 là nhịp giả định; 120 màn có giới hạn. Chúc phúc chỉ khi còn cá chưa claim.');
v(p,'A33','Nguồn thiết kế đã đối chiếu');
v(p,'F36','Roadmap Tổng quan!C16: Normal 15–20, Hard 25–30, Bonus 30–35, Boss 50–60.');
v(p,'F37','GDD mục V.2: 50–150 gem/màn, chest 300, ô nhiệm vụ tạm 200, booster 100.');
v(p,'F38','Ưu tiên roadmap 120 màn cho reward; giá mới là đề xuất, cần playtest.');
v(p,'F39','Mở ô nhiệm vụ tạm 200 gem khác hồi sinh; cần chốt cơ chế trước triển khai.');
for(const [r,x] of [[7,18],[8,28],[9,55],[10,33],[16,20],[19,30],[20,20],[22,30]])v(p,`C${r}`,x);
for(const [r,x] of [[7,'Roadmap: 15–20; chọn 18'],[8,'Roadmap: 25–30; chọn 28'],[9,'Roadmap: Boss 50–60; chọn 55'],[10,'Roadmap: Bonus 30–35; chọn 33']])v(p,`F${r}`,x);
v(out,'F46','Mục tiêu thử nghiệm: ví tăng chậm khi chơi đều; không ép người chơi phải chi hết.');
const road=wb.worksheets.add('120 man');
road.showGridLines=false;road.getRange('A1:H126').format.font={name:'Arial',size:11};road.getRange('A1:H126').format.rowHeight=24;road.getRange('A1:H126').format.columnWidth=19;road.getRange('B1:B126').format.columnWidth=23;
v(road,'A2','THƯỞNG 120 MÀN');v(road,'A3','Giá cũ theo EconomyConfig, chưa kiểm tra override từng màn. WR là mục tiêu thiết kế.');
road.getRange('A5:H5').values=[['Level','Phase','Độ khó','Target WR','Smart WR','Gem cũ','Gem mới','Chênh lệch']];
const sourceRows=JSON.parse(await fs.readFile(`${dir}/roadmap.json`,'utf8'));
road.getRange('A6:E125').values=sourceRows;
for(let i=0;i<120;i++){const r=i+6;const t=sourceRows[i][2];const pr={Normal:7,Hard:8,SuperHard:9,Bonus:10}[t];f(road,`F${r}`,`='Truoc sau'!B${pr}`);f(road,`G${r}`,`='Truoc sau'!C${pr}`);f(road,`H${r}`,`=G${r}-F${r}`);}
v(road,'A126','Tổng');for(const c of ['F','G','H'])f(road,`${c}126`,`=SUM(${c}6:${c}125)`);road.getRange('D6:E125').setNumberFormat('0.0%');road.freezePanes.freezeRows(5);
v(p,'A42','Chúc phúc cá nhị sắc');v(p,'B42','Theo từng fish');v(p,'C42',90);v(p,'D42','gem/lần');v(p,'F42','Đề xuất tier cao hơn đơn sắc 60 gem');
v(p,'A43','Thưởng cá nhị sắc');v(p,'C43',45);v(p,'D43','gem/thành công');v(p,'F43','Chỉ claim một lần mỗi fish');p.getRange('C42:C43').format.fill='#FFF2CC';
v(out,'A50','Chúc phúc bộ sưu tập');out.getRange('A51:E51').values=[['Nhóm','Số cá','Chi phí kỳ vọng','Thưởng một lần','Tiêu ròng']];
out.getRange('A52:B53').values=[['Đơn sắc',7],['Nhị sắc',21]];
f(out,'C52',"=B52*'Truoc sau'!C25/'Truoc sau'!C24");f(out,'D52',"=B52*'Truoc sau'!C26");f(out,'E52','=C52-D52');
f(out,'C53',"=B53*'Truoc sau'!C42/'Truoc sau'!C24");f(out,'D53',"=B53*'Truoc sau'!C43");f(out,'E53','=C53-D53');v(out,'F53','28 cá từ roadmap, không bao gồm cá hiếm Lucky Spin.');
v(out,'A54','Tổng bộ sưu tập');for(const c of ['B','C','D','E'])f(out,`${c}54`,`=SUM(${c}52:${c}53)`);
v(out,'F27','Nhịp giả định cho cá đơn sắc; đặt 0 khi hết cá đủ điều kiện.');
v(out,'F34','Chỉ cộng gói tháng khi đã mua và claim; 30 ngày là giả định thời hạn.');
// Parameter rows 18..29 own the probability, reward and price inputs.
f(out,'B7',"=B21*'Truoc sau'!C18*'Truoc sau'!C19+B22*'Truoc sau'!C20+B23*'Truoc sau'!C21*'Truoc sau'!C22");
f(out,'B8',"=B24*'Truoc sau'!C16+B33*'Truoc sau'!C15+(B25+B26)*'Lucky Spin'!C16+B27*'Truoc sau'!C24*'Truoc sau'!C26");
f(out,'B9',"=B34*'Truoc sau'!C23");
f(out,'B11',"=B28*'Truoc sau'!C27+B29*'Truoc sau'!C28+B27*'Truoc sau'!C25");
f(out,'B12',"=B30*'Truoc sau'!C11+B31*'Truoc sau'!C12+B32*'Truoc sau'!C13+B33*'Truoc sau'!C14+B26*'Truoc sau'!C29");
f(out,'B37',"='Truoc sau'!C25/'Truoc sau'!C24-'Truoc sau'!C26");
f(out,'B38',"='Truoc sau'!C25/'Truoc sau'!C24");
f(spin,'C18',"=C16-'Truoc sau'!C29");
for(let r=6;r<=29;r++)f(p,`E${r}`,`=IF(ISNUMBER(B${r}),C${r}-B${r},"n.a.")`);
p.getRange('B19:C25').setNumberFormat('#,##0.00');for(const r of [18,21,24])p.getRange(`B${r}:C${r}`).setNumberFormat('0.0%');
wb.recalculate();
if(Math.abs(out.getRange('B13').values[0][0]-18)>0.0001)throw new Error('Net mismatch');
if(Math.abs(out.getRange('E54').values[0][0]-3465)>0.0001)throw new Error('Collection mismatch');
// Verify a representative live input change, then restore it.
v(out,'B26',1);wb.recalculate();if(Math.abs(out.getRange('B13').values[0][0]+52)>0.0001)throw new Error('Paid spin dependency');v(out,'B26',0);wb.recalculate();
for(const s of [out,p,spin,road]){const headers=s===out?[5,16,51]:[5];for(const r of headers)s.getRange(`A${r}:${s===road?'H':'F'}${r}`).format={fill:'#EEEEEE',font:{name:'Arial',bold:true,color:'#000000'},horizontalAlignment:'center'};}
console.log((await wb.inspect({kind:'table',range:"'Can bang'!A6:C14",include:'values,formulas',tableMaxRows:10,tableMaxCols:3})).ndjson);
console.log((await wb.inspect({kind:'match',searchTerm:'#REF!|#DIV/0!|#VALUE!|#NAME\\?|#NUM!',options:{useRegex:true,maxResults:20}})).ndjson);
for(const [s,range] of [[out,'A5:F14'],[p,'A5:F15'],[spin,'A5:F20'],[road,'A5:H16']]){const b=await wb.render({sheetName:s.name,range,scale:1.3,format:'png'});await fs.writeFile(`${dir}/${s.name}.png`,new Uint8Array(await b.arrayBuffer()));}
await (await SpreadsheetFile.exportXlsx(wb)).save(`${dir}/Can_bang_gem.xlsx`);
