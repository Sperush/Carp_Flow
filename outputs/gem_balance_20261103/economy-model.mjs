import fs from 'node:fs/promises';
import {Workbook,SpreadsheetFile} from '@oai/artifact-tool';
const dir='D:/ProjectLearn3D/bento/outputs/gem_balance_20261103';
const snapshot=JSON.parse(await fs.readFile(`${dir}/unity-economy-snapshot.json`,'utf8'));
const data={levels:[]};for(const line of snapshot.data.executionLogs.split('\n')){const m=line.match(/SNAPSHOT\|([^|]+)\|(.*)/);if(!m)continue;try{let o=JSON.parse(m[2]);o=o.MonoBehaviour||o;if(m[1]==='level')data.levels.push(o);else data[m[1]]=o;}catch{}}
const roadmap=JSON.parse(await fs.readFile(`${dir}/roadmap.json`,'utf8'));
data.levels.sort((a,b)=>a.levelNumber-b.levelNumber);
if(data.levels.length!==120||data.levels.some((l,i)=>l.levelNumber!==i+1))throw new Error('Expected all 120 authored level files');
const wb=Workbook.create();const names=['Tong quan','Tham so','Mo phong 30 ngay','Dong tien','Phan thuong','Hanh vi','Ca va chuc phuc','Du lieu man','Huong dan'];
const S=Object.fromEntries(names.map(n=>[n,wb.worksheets.add(n)]));const cells={};
const V=(s,a,x)=>S[s].getRange(a).values=[[x]];const F=(s,a,x)=>S[s].getRange(a).formulas=[[x]];
function block(s,a,m){S[s].getRange(a).write(m)}
function header(s,row,cols){block(s,`A${row}`, [cols]);S[s].getRangeByIndexes(row-1,0,1,cols.length).format={fill:'#EAECEE',font:{name:'Arial',size:11,bold:true},horizontalAlignment:'center',wrapText:true,rowHeight:36};}
for(const [n,s] of Object.entries(S)){s.showGridLines=false;s.getRange('A1:T100').format.font={name:'Arial',size:11};s.getRange('A1:T100').format.rowHeight=24;s.getRange('A1:A100').format.columnWidth=28;s.getRange('B1:T100').format.columnWidth=17;s.getRange('B1:T100').setNumberFormat('#,##0.00');V(n,'A2',n==='Tong quan'?'CARP FLOW — QUẢN LÝ KINH TẾ GEM':n.toUpperCase());s.getRange('A2').format.font={name:'Arial',size:16,bold:true};s.freezePanes.freezeRows(5);}
const param='Tham so';V(param,'A3','Chế độ mô phỏng');V(param,'B3',2);V(param,'D3','1 = hiện tại, 2 = đề xuất');S[param].getRange('B3').dataValidation={rule:{type:'list',values:['1','2']}};V(param,'A4','B: snapshot Unity. C: tham số đề xuất. E: giá trị đang dùng trong mô phỏng.');
header(param,5,['Mã','Hiện tại','Đề xuất','Thay đổi','Đang dùng','Đơn vị','Nguồn','Lý do / điều kiện']);
let pr=6;
function P(id,old,pro,unit,source,note){const r=pr++;cells[id]=r;block(param,`A${r}`,[[id,old,pro,null,null,unit,source,note]]);F(param,`D${r}`,`=C${r}-B${r}`);F(param,`E${r}`,`=CHOOSE($B$3,B${r},C${r})`);return r}
P('start_gems',data.economy.startGems,200,'gem','EconomyConfig.startGems','Người chơi mới; không lấy ví save dùng test');
P('reward_normal',15,18,'gem/màn','Level assets rewardGems','15 là thưởng của màn có ý đồ Normal; enum đang đảo Normal/Bonus');
P('reward_hard',25,28,'gem/màn','Level assets rewardGems','Roadmap 25–30');P('reward_super',50,55,'gem/màn','Level assets rewardGems','Roadmap 50–60');P('reward_bonus',30,33,'gem/màn','Level assets rewardGems','Roadmap 30–35');
P('reward_multiplier',1,1,'lần','RemoteKeys.RewardMultiplier','Snapshot base; chưa có Play session/Firebase đang active');
for(let i=0;i<3;i++){const b=data.boosters.boosters[i];P(`price_${i}`,data.shop.boosterOffers[i].gemCost,b.gemPrice,'gem/cái','ShopCatalog + BoosterConfig','Đề xuất HUD và Shop cùng giá theo loại');P(`unlock_${i}`,b.unlockLevel,b.unlockLevel,'level','BoosterConfig.unlockLevel','Quà nhận khi đã tới level mở khóa');P(`gift_${i}`,b.unlockGift,b.unlockGift,'cái/lần','BoosterConfig.unlockGift','Một lần/loại; tutorial không cộng thêm nếu còn tồn kho');}
P('hud_price',100,100,'gem/cái','RemoteKeys.HudBoosterGemPrice','Hiện HUD mọi loại 100; mô hình dùng giá shop thận trọng, có tỷ trọng HUD ở Hanh vi');
P('spin_paid_enabled',0,1,'0/1','LuckySpinService + LuckySpinPopup','Hiện chưa có quay gem; cần code mới sau duyệt');P('spin_paid_price',0,80,'gem/lượt','Đề xuất','EV gem phải thấp hơn giá quay');P('spin_paid_cap',0,3,'lượt/ngày','Đề xuất','Giới hạn mua; phần vượt cap không tính');P('spin_free_cap',data.spin.freeSpinsPerDay,1,'lượt/ngày','LuckySpinConfig','');P('spin_ad_cap',data.spin.adSpinsPerDay,1,'lượt/ngày','LuckySpinConfig','Giảm nguồn booster và gem từ quảng cáo');
P('bronze_ad_cap',data.shop.chests[0].adClaimsPerDay,1,'lượt/ngày','ShopCatalog.chests[0]','Nhận một món ngẫu nhiên');P('silver_price',data.shop.chests[1].gemCost,120,'gem/rương','ShopCatalog.chests[1]','Giảm giá vì rương trả một món, không phải ba');
P('task_count',data.daily.tasksPerDay,4,'task/ngày','DailyTaskConfig','Hiện chọn 4 trong 7 template không lặp');P('task_bonus',data.daily.completionBonus.amount,20,'gem/ngày','DailyTaskConfig.completionBonus','Chỉ khi claim đủ 4 task; hiện 200 là nguồn gem lớn');
P('revive_enabled',0,1,'0/1','FailedPopup.OnPlayOnClicked','Hiện chỉ quảng cáo; mô hình chưa giả định mất gem khi xem ads');P('revive_first',0,100,'gem/lần','Đề xuất','Lần 1 trong một lượt màn');P('revive_second',0,150,'gem/lần','Đề xuất','Lần 2 trong một lượt màn');
P('pass_gems',data.shop.dragonPassDaily.amount,100,'gem/ngày','ShopCatalog.dragonPassDaily','Hiện passActive không hết hạn; đề xuất kỳ hạn 30 ngày');P('pass_days',0,30,'ngày','ShopService + PlayerData','0 hiện tại nghĩa là chưa có expiry; không phải hết hiệu lực');
P('mono_rate',0.5,0.5,'xác suất','FishCollectionConfig','Yêu cầu giữ 50%');P('mono_cost',20,30,'gem/lần','FishCollectionConfig','Tăng sink nhẹ, tránh chi phí lớn ở đầu game');P('mono_reward',20,20,'gem/cá','FishCollectionService.Claim','Một lần mỗi cá');P('bi_rate',0.4,0.5,'xác suất','FishCollectionConfig','Đưa 21 cá nhị sắc từ 40% về 50% theo yêu cầu');P('bi_cost',30,50,'gem/lần','FishCollectionConfig','Tách chi phí theo tier');P('bi_reward',30,30,'gem/cá','FishCollectionService.Claim','Một lần mỗi cá');
P('hud_ad_cap',999,1,'booster/ngày','GameHUD.OnBoosterClicked','Hiện không có cap trong nhánh HUD; 999 biểu thị không giới hạn trong model');
const packBase=pr;for(let i=0;i<data.shop.gemPacks.length;i++)P(`pack_${i+1}_gems`,data.shop.gemPacks[i].gems,data.shop.gemPacks[i].gems,'gem/gói','ShopCatalog.gemPacks',`Giá nhãn ${data.shop.gemPacks[i].priceLabel}; giữ nguyên, không định giá tiền thật lại`);
const ref=(id,col='E')=>`'Tham so'!${col}${cells[id]}`;
S[param].getRange(`C6:C${pr-1}`).format.fill='#FFF2CC';S[param].getRange('G1:G100').format.columnWidth=38;S[param].getRange('H1:H100').format.columnWidth=83;for(const id of ['mono_rate','bi_rate'])S[param].getRange(`B${cells[id]}:E${cells[id]}`).setNumberFormat('0.0%');
// Reward pools preserve raw current amounts and weights, with proposed pools alongside.
const pool='Phan thuong';V(pool,'A3','Mỗi lần chỉ nhận một món. EV là kỳ vọng; vật phẩm không đổi thành gem trong ví.');
header(pool,5,['Pool','Loại','SL cũ','Weight cũ','SL mới','Weight mới','P cũ','P mới','Gem cũ','Gem mới','Storm cũ','Storm mới','Rainbow cũ','Rainbow mới','Vortex cũ','Vortex mới','Cá hiếm mới']);
const typeNames=['Gem','Storm','Rainbow','Vortex','RareFish'];let rr=6;const bounds={};
function addPool(name,old,newRows){const start=rr;const count=Math.max(old.length,newRows.length);for(let i=0;i<count;i++){const o=old[i]||{type:4,amount:0,weight:0};const n=newRows[i]||{type:o.type,amount:0,weight:0};block(pool,`A${rr}`,[[name,typeNames[n.type],o.amount,o.weight,n.amount,n.weight]]); // Types for old/new can differ; EV formulas below use exact source type.
F(pool,`G${rr}`,`=IF(SUMIFS($D$6:$D$65,$A$6:$A$65,A${rr})=0,0,D${rr}/SUMIFS($D$6:$D$65,$A$6:$A$65,A${rr}))`);
F(pool,`H${rr}`,`=IF(SUMIFS($F$6:$F$65,$A$6:$A$65,A${rr})=0,0,F${rr}/SUMIFS($F$6:$F$65,$A$6:$A$65,A${rr}))`);
for(let t=0;t<4;t++){const oc=String.fromCharCode(73+t*2),nc=String.fromCharCode(74+t*2);F(pool,`${oc}${rr}`,o.type===t?`=C${rr}*G${rr}`:'=0');F(pool,`${nc}${rr}`,n.type===t?`=E${rr}*H${rr}`:'=0');}F(pool,`Q${rr}`,n.type===4?`=E${rr}*H${rr}`:'=0');rr++;}bounds[name]=[start,rr-1];}
const R=(type,amount,weight)=>({type,amount,weight});
const oldspin=data.spin.segments.map(x=>R(x.reward.type,x.reward.amount,x.weight));
// Keep visible reward types aligned across versions; new rare fish replaces last gem cell.
addPool('Spin',oldspin,[R(0,10,30),R(1,1,17),R(0,30,20),R(2,1,13),R(0,60,8),R(3,1,9),R(0,100,2),R(4,1,1)]);
addPool('Task',data.daily.pool.map(x=>R(x.reward.type,x.reward.amount,1)),[R(0,20,25),R(0,30,20),R(0,50,5),R(1,1,17),R(2,1,17),R(3,1,16),R(0,0,0)]);
addPool('Gift',[R(0,data.shop.dailyFreeGift.amount,1)],[R(0,30,50),R(1,1,17),R(2,1,17),R(3,1,16)]);
addPool('Bronze',data.shop.chests[0].rewards.map(x=>R(x.type,x.amount,x.weight>0?x.weight:1)),[R(0,30,60),R(1,1,40)]);
addPool('Silver',data.shop.chests[1].rewards.map(x=>R(x.type,x.amount,x.weight>0?x.weight:1)),[R(1,1,30),R(2,1,25),R(3,1,15),R(0,20,30)]);
// Old/new reward type columns are explicit to avoid misleading the replaced Spin/Task slots.
V(pool,'R5','Loại cũ');V(pool,'S5','Loại mới');let tr=6;for(const [name,old] of [['Spin',oldspin],['Task',data.daily.pool.map(x=>R(x.reward.type,x.reward.amount,1))],['Gift',[R(0,30,1)]],['Bronze',data.shop.chests[0].rewards],['Silver',data.shop.chests[1].rewards]]){for(let r=bounds[name][0];r<=bounds[name][1];r++){V(pool,`R${r}`,old[r-bounds[name][0]]?typeNames[old[r-bounds[name][0]].type]:'Không có');F(pool,`S${r}`,`=B${r}`);}}
S[pool].getRange(`E6:F${rr-1}`).format.fill='#FFF2CC';S[pool].getRange(`G6:H${rr-1}`).setNumberFormat('0.0%');
function ev(name,t,mode){const col=['I','K','M','O'][t];const c=mode===1?col:String.fromCharCode(col.charCodeAt(0)+1);const [a,b]=bounds[name];return `SUM('Phan thuong'!${c}${a}:${c}${b})`;}
// Editable player behavior. New feature slots have stable IDs and feed the same flow engine.
const beh='Hanh vi';V(beh,'A3','Hồ sơ mô phỏng');V(beh,'B3',2);V(beh,'D3','1 = Nhẹ, 2 = Đều, 3 = Tích cực');S[beh].getRange('B3').dataValidation={rule:{type:'list',values:['1','2','3']}};
header(beh,5,['Mã hoạt động','Nhẹ','Đều','Tích cực','Đang dùng','Đơn vị / điều kiện']);const br={};let hr=6;
function H(id,a,b,c,note){const r=hr++;br[id]=r;block(beh,`A${r}`,[[id,a,b,c,null,note]]);F(beh,`E${r}`,`=CHOOSE($B$3,B${r},C${r},D${r})`);}
H('wins',4,8,12,'màn thắng/ngày; không phải số lần thử');H('spin_free',1,1,1,'lượt/ngày');H('spin_ad',0,1,3,'lượt mong muốn; tự chặn theo cap');H('spin_paid',0,0,1,'lượt mong muốn; hiện tại tự tắt');H('tasks',2,4,4,'task claim/ngày; EV mẫu đều, chưa mô phỏng task khó');H('bonus',0,1,1,'xác suất claim đủ bonus; chỉ tính khi claim đủ task');H('gift',1,1,1,'lần/ngày');H('bronze',0,1,3,'lượt mong muốn; tự chặn cap');H('silver',0,0,0.2,'lượt/ngày; 0.2 nghĩa là 1 rương/5 ngày');H('pass',0,0,0,'0/1: chỉ bật sau khi đã mua');H('revive1',0.1,0.5,1.2,'gem revive/ngày; không gồm hồi sinh bằng ads');H('revive2',0,0.1,0.3,'gem revive lần 2/ngày; mỗi lượt màn tối đa 1 lần 2');
for(let i=0;i<3;i++)H(`hud_ad_${i}`,0.1,0.3,1,'booster quảng cáo mong muốn/ngày; tổng bị cap');
for(let i=0;i<3;i++)H(`use_${i}`,[1,0.5,0.3][i],[3.3,2.2,1.4][i],[4,3,2.2][i],'booster dùng/ngày; giả định để thử, chưa có telemetry');
H('hud_share',0.5,0.5,0.5,'tỷ trọng mua thiếu booster qua HUD, còn lại Shop');H('fish_share',0.5,0.7,1,'tỷ trọng cá mới mở được chúc phúc đến thành công');
for(let i=1;i<=5;i++)H(`pack_${i}`,0,0,0,'gói/ngày bình quân; mặc định không mua gem');
for(let i=1;i<=12;i++)H(`custom_${i}`,0,0,0,'lần/ngày; cùng ID trong Dong tien');
S[beh].getRange(`B6:D${hr-1}`).format.fill='#FFF2CC';S[beh].getRange('F1:F100').format.columnWidth=76;
const hv=(id,col='E')=>`'Hanh vi'!${col}${br[id]}`;
// Per-event flow ledger. New features need only one event row + frequency in Hanh vi.
const flow='Dong tien';V(flow,'A3','Nhập thêm custom: bật 1, điền gem/booster ròng mỗi lần và tần suất cùng mã ở Hanh vi.');header(flow,5,['Mã','Bật cũ','Bật mới','Gem cũ/lần','Gem mới/lần','Storm cũ','Storm mới','Rainbow cũ','Rainbow mới','Vortex cũ','Vortex mới','Tần suất cũ','Tần suất mới','Ghi chú']);
const flows=[];let fr=6;
function event(id,oldOn,newOn,amounts,oldFreq,newFreq,note){const r=fr++;flows.push({id,r});block(flow,`A${r}`,[[id,oldOn,newOn]]);for(let t=0;t<4;t++){for(let m=1;m<=2;m++){const col=String.fromCharCode(68+t*2+m-1);F(flow,`${col}${r}`,`=${amounts(t,m)}`);}}F(flow,`L${r}`,`=B${r}*(${oldFreq})`);F(flow,`M${r}`,`=C${r}*(${newFreq})`);V(flow,`N${r}`,note);return r;}
for(const id of ['spin_free','spin_ad','spin_paid','tasks','bonus','gift','bronze','silver','pass','revive1','revive2']){
let amt=(t,m)=>'0',oldfreq=hv(id),newfreq=hv(id),o=1,n=1,note='';
if(id.startsWith('spin')){amt=(t,m)=>ev('Spin',t,m)+(t===0&&id==='spin_paid'?`-${ref('spin_paid_price',m===1?'B':'C')}`:'');const cap=id==='spin_free'?'spin_free_cap':id==='spin_ad'?'spin_ad_cap':'spin_paid_cap';oldfreq=`MIN(${hv(id)},${ref(cap,'B')})`;newfreq=`MIN(${hv(id)},${ref(cap,'C')})`;if(id==='spin_paid')o=0;note='EV theo pool Spin; free/ad/paid dùng cùng pool';}
if(id==='tasks'){amt=(t,m)=>ev('Task',t,m);oldfreq=`MIN(${hv(id)},${ref('task_count','B')})`;newfreq=`MIN(${hv(id)},${ref('task_count','C')})`;note='Hiện reward gắn template; đề xuất pool random riêng';}
if(id==='bonus'){amt=(t,m)=>t===0?ref('task_bonus',m===1?'B':'C'):'0';oldfreq=`IF(${hv('tasks')}>=${ref('task_count','B')},MIN(1,${hv(id)}),0)`;newfreq=`IF(${hv('tasks')}>=${ref('task_count','C')},MIN(1,${hv(id)}),0)`;}
if(id==='gift'){amt=(t,m)=>ev('Gift',t,m);oldfreq=`MIN(1,${hv(id)})`;newfreq=oldfreq;}
if(id==='bronze'){amt=(t,m)=>ev('Bronze',t,m);oldfreq=`MIN(${hv(id)},${ref('bronze_ad_cap','B')})`;newfreq=`MIN(${hv(id)},${ref('bronze_ad_cap','C')})`;note='Một phần thưởng, không cộng mọi món';}
if(id==='silver'){amt=(t,m)=>ev('Silver',t,m)+(t===0?`-${ref('silver_price',m===1?'B':'C')}`:'');note='Trừ giá rương và cộng EV món nhận cùng lúc';}
if(id==='pass'){amt=(t,m)=>t===0?ref('pass_gems',m===1?'B':'C'):'0';oldfreq=`MIN(1,${hv(id)})`;newfreq=oldfreq;note='Hiện không expiry; model30 ngày chỉ tính một kỳ đề xuất';}
if(id.startsWith('revive')){o=0;amt=(t,m)=>t===0?`-${ref(id==='revive1'?'revive_first':'revive_second',m===1?'B':'C')}`:'0';note='Chức năng gem mới; hiện quảng cáo không trừ gem';}
event(id,o,n,amt,oldfreq,newfreq,note);}
for(let i=0;i<3;i++){const total=`SUM('Hanh vi'!E${br.hud_ad_0}:E${br.hud_ad_2})`;event(`hud_ad_${i}`,1,1,(t)=>t===i+1?'1':'0',hv(`hud_ad_${i}`),`IF(${total}=0,0,${hv(`hud_ad_${i}`)}*MIN(1,${ref('hud_ad_cap','C')}/${total}))`,'Chỉ khi hết booster và có rewarded ad; tần suất là giả định thực hiện');}
for(let i=1;i<=5;i++)event(`pack_${i}`,1,1,(t,m)=>t===0?ref(`pack_${i}_gems`,m===1?'B':'C'):'0',hv(`pack_${i}`),hv(`pack_${i}`),'Gem IAP, không phải thu miễn phí');
const customStart=fr;for(let i=1;i<=12;i++){const r=event(`custom_${i}`,0,0,()=> '0',hv(`custom_${i}`),hv(`custom_${i}`),'Nhập số âm cho tiêu, số dương cho nhận; không ghi lại flow đã có');S[flow].getRange(`B${r}:K${r}`).format.fill='#FFF2CC';}const flowEnd=fr-1;
S[flow].getRange('N1:N100').format.columnWidth=78;
// Source records and resolved 600-level schedule. Current procedural mapping follows LevelDatabase.Get exactly.
const lev='Du lieu man';V(lev,'A3','Đủ120 file level trong Data/Levels; list hiện gắn51. Mô hình dùng đủ120 file; sau120 dùng template31–50.');
block(lev,'A5:D5',[['Level Unity','Enum hiện tại','Gem riêng','Ý đồ theo reward']]);block(lev,'F5:I5',[['Level roadmap','Phase','Tag ý đồ','Target WR']]);block(lev,'K5:Q5',[['Level mô hình','Màn nguồn cũ','Màn nguồn mới','Gem cũ','Gem mới','Lũy kế cũ','Lũy kế mới']]);
block(lev,'A6',data.levels.map(l=>[l.levelNumber,['Normal','Bonus','Hard','SuperHard'][l.difficulty],l.rewardGems,l.rewardGems===15?'Normal':l.rewardGems===30?'Bonus':l.rewardGems===25?'Hard':'SuperHard']));block(lev,'F6',roadmap.map(r=>r.slice(0,4)));
for(let i=1;i<=600;i++){const r=i+5;const old=i<=120?i:31+(i-1)%20;const next=old;block(lev,`K${r}`,[[i,old,next]]);F(lev,`N${r}`,`=INDEX($C$6:$C$125,L${r})*${ref('reward_multiplier','B')}`);const tag=roadmap[next-1][2];F(lev,`O${r}`,`=${ref({Normal:'reward_normal',Hard:'reward_hard',SuperHard:'reward_super',Bonus:'reward_bonus'}[tag],'C')}*${ref('reward_multiplier','C')}`);F(lev,`P${r}`,r===6?`=N${r}`:`=P${r-1}+N${r}`);F(lev,`Q${r}`,r===6?`=O${r}`:`=Q${r-1}+O${r}`);}
S[lev].getRange('A1:Q605').format.font={name:'Arial',size:10};S[lev].getRange('A1:Q605').format.rowHeight=22;S[lev].getRange('A1:Q605').format.columnWidth=17;S[lev].getRange('I6:I125').setNumberFormat('0.0%');
// Per-fish finite expected-cost schedule, never a repeatable daily faucet.
const fish='Ca va chuc phuc';V(fish,'A3','Kỳ vọng chi phí đến thành công = phí/xác suất. Mỗi cá chỉ claim một lần.');header(fish,5,['ID','Tên cá','Level mở','P cũ','Phí cũ','Thưởng cũ','P mới','Phí mới','Thưởng mới','Net tiêu cũ','Net tiêu mới','Net đang dùng']);
data.fish.fishList.forEach((d,i)=>{const r=i+6;block(fish,`A${r}`,[[d.id,d.displayName,d.unlockLevel,d.graftingRate/100,d.graftingCostGems,d.rewardGems]]);const tier=i<7?'mono':'bi';F(fish,`G${r}`,`=${ref(tier+'_rate','C')}`);F(fish,`H${r}`,`=${ref(tier+'_cost','C')}`);F(fish,`I${r}`,`=${ref(tier+'_reward','C')}`);F(fish,`J${r}`,`=E${r}/D${r}-F${r}`);F(fish,`K${r}`,`=H${r}/G${r}-I${r}`);F(fish,`L${r}`,`=CHOOSE('Tham so'!$B$3,J${r},K${r})`);});V(fish,'A35','Tổng 28 cá');for(const c of ['J','K','L'])F(fish,`${c}35`,`=SUM(${c}6:${c}33)`);S[fish].getRange('B1:B40').format.columnWidth=28;S[fish].getRange('D6:D33').setNumberFormat('0.0%');S[fish].getRange('G6:G33').setNumberFormat('0.0%');
// One active 30-day roll-forward; changing selector reuses the same build.
const sim='Mo phong 30 ngay';V(sim,'A3','Chế độ');F(sim,'B3',`=CHOOSE('Tham so'!B3,"Hiện tại","Đề xuất")`);V(sim,'D3','Hồ sơ');F(sim,'E3',`=CHOOSE('Hanh vi'!B3,"Nhẹ","Đều","Tích cực")`);V(sim,'A4','Ví âm = nhu cầu chi vượt khả năng; mô hình không tự ép mua IAP hay giới hạn tiêu theo ví.');
header(sim,5,['Ngày','Từ level','Tới level','Ví đầu','Gem qua màn','Gem lặp ròng','Chúc phúc net','Mua booster','Ví cuối','Storm đầu','Storm nhận','Storm dùng','Storm mua','Storm cuối','Rainbow đầu','Rainbow nhận','Rainbow dùng','Rainbow mua','Rainbow cuối','Vortex đầu','Vortex nhận','Vortex dùng','Vortex mua','Vortex cuối','Cá hoàn tất KV']);
const usedCols=[['J','K','L','M','N'],['O','P','Q','R','S'],['T','U','V','W','X']];
function flowTotal(t,m){const col=String.fromCharCode(68+t*2+m-1);const fq=m===1?'L':'M';return `SUMPRODUCT('Dong tien'!${col}6:${col}${flowEnd},'Dong tien'!${fq}6:${fq}${flowEnd})`;}
for(let d=1;d<=30;d++){const r=d+5;V(sim,`A${r}`,d);F(sim,`B${r}`,d===1?'=1':`=C${r-1}+1`);F(sim,`C${r}`,`=B${r}+${hv('wins')}-1`);F(sim,`D${r}`,d===1?`=${ref('start_gems')}`:`=I${r-1}`);F(sim,`E${r}`,`=IF(C${r}>600,"Ngoài 600 màn",CHOOSE('Tham so'!$B$3,SUMIFS('Du lieu man'!$N$6:$N$605,'Du lieu man'!$K$6:$K$605,">="&B${r},'Du lieu man'!$K$6:$K$605,"<="&C${r}),SUMIFS('Du lieu man'!$O$6:$O$605,'Du lieu man'!$K$6:$K$605,">="&B${r},'Du lieu man'!$K$6:$K$605,"<="&C${r})))`);
F(sim,`F${r}`,`=CHOOSE('Tham so'!$B$3,${flowTotal(0,1)},${flowTotal(0,2)})`);F(sim,`G${r}`,`=SUMIFS('Ca va chuc phuc'!$L$6:$L$33,'Ca va chuc phuc'!$C$6:$C$33,">="&B${r},'Ca va chuc phuc'!$C$6:$C$33,"<="&C${r})*${hv('fish_share')}`);F(sim,`Y${r}`,`=COUNTIFS('Ca va chuc phuc'!$C$6:$C$33,">="&B${r},'Ca va chuc phuc'!$C$6:$C$33,"<="&C${r})*${hv('fish_share')}`);
for(let t=0;t<3;t++){const [a,b,c,e,z]=usedCols[t];F(sim,`${a}${r}`,d===1?'=0':`=${z}${r-1}`);const gifts=`IF(AND(${ref('unlock_'+t)}>=B${r},${ref('unlock_'+t)}<=C${r}+1),${ref('gift_'+t)},0)`; // Correct boundary: threshold must be newly crossed by currentLevel = won+1.
const giftOnce=d===1?`IF(C${r}+1>=${ref('unlock_'+t)},${ref('gift_'+t)},0)`:`IF(AND(B${r}<${ref('unlock_'+t)},C${r}+1>=${ref('unlock_'+t)}),${ref('gift_'+t)},0)`;
F(sim,`${b}${r}`,`=CHOOSE('Tham so'!$B$3,${flowTotal(t+1,1)},${flowTotal(t+1,2)})+${giftOnce}`);F(sim,`${c}${r}`,`=IF(C${r}+1>=${ref('unlock_'+t)},${hv('use_'+t)},0)`);F(sim,`${e}${r}`,`=MAX(0,${c}${r}-${a}${r}-${b}${r})`);F(sim,`${z}${r}`,`=MAX(0,${a}${r}+${b}${r}+${e}${r}-${c}${r})`);}
F(sim,`H${r}`,`=M${r}*IF('Tham so'!$B$3=1,${ref('hud_price','B')}*${hv('hud_share')}+${ref('price_0','B')}*(1-${hv('hud_share')}),${ref('price_0','C')})+R${r}*IF('Tham so'!$B$3=1,${ref('hud_price','B')}*${hv('hud_share')}+${ref('price_1','B')}*(1-${hv('hud_share')}),${ref('price_1','C')})+W${r}*IF('Tham so'!$B$3=1,${ref('hud_price','B')}*${hv('hud_share')}+${ref('price_2','B')}*(1-${hv('hud_share')}),${ref('price_2','C')})`);F(sim,`I${r}`,`=D${r}+E${r}+F${r}-G${r}-H${r}`);}
S[sim].getRange('A1:Y38').format.columnWidth=16;S[sim].getRange('A5:Y5').format.rowHeight=45;S[sim].getRange('A6:C35').setNumberFormat('0');S[sim].getRange('I6:I35').conditionalFormats.add('cellIs',{operator:'lessThan',formula:0,format:{fill:'#FCE4D6',font:{color:'#9C0006'}}});
// Compact daily old/new comparison for the selected behavior, plus full simulation outputs.
const sum='Tong quan';V(sum,'A3','Đọc từ Unity MCP 03/11/2026. Bản này thay bản nháp cũ; chưa áp dụng vào game.');V(sum,'A4','Chỉnh đề xuất ở Tham so / Phan thuong, hành vi ở Hanh vi. Chuyển chế độ để xem cùng mô hình 30 ngày.');header(sum,5,['Chỉ số','Hiện tại','Đề xuất','Thay đổi','Đơn vị','Ý nghĩa']);
const sr={};let srn=6;function metric(id,label,old,pro,unit,note){const r=srn++;sr[id]=r;V(sum,`A${r}`,label);F(sum,`B${r}`,`=${old}`);F(sum,`C${r}`,`=${pro}`);F(sum,`D${r}`,`=C${r}-B${r}`);V(sum,`E${r}`,unit);V(sum,`F${r}`,note);return r}
metric('spinGem','Gem kỳ vọng / spin',ev('Spin',0,1),ev('Spin',0,2),'gem','Không gồm giá trị booster/cá');
metric('taskGem','Gem kỳ vọng / task',ev('Task',0,1),ev('Task',0,2),'gem','Reward trung bình của pool');
metric('bronzeGem','Gem kỳ vọng / Bronze',ev('Bronze',0,1),ev('Bronze',0,2),'gem','Hiện 25, không phải 50 guaranteed');
metric('silverValue','Giá trị quy đổi / Silver',`${ev('Silver',0,1)}+${ev('Silver',1,1)}*${ref('price_0','B')}+${ev('Silver',2,1)}*${ref('price_1','B')}+${ev('Silver',3,1)}*${ref('price_2','B')}`,`${ev('Silver',0,2)}+${ev('Silver',1,2)}*${ref('price_0','C')}+${ev('Silver',2,2)}*${ref('price_1','C')}+${ev('Silver',3,2)}*${ref('price_2','C')}`,'gem tương đương','Chỉ để so giá, không cộng vào ví');
metric('silverRatio','Silver giá trị / giá bán',`B${sr.silverValue}/${ref('silver_price','B')}`,`C${sr.silverValue}/${ref('silver_price','C')}`,'tỷ lệ','Rương tùy chọn có chiết khấu vì random');S[sum].getRange(`B${sr.silverRatio}:D${sr.silverRatio}`).setNumberFormat('0.0%');
metric('level120','Thưởng 120 màn',"SUM('Du lieu man'!N6:N125)","SUM('Du lieu man'!O6:O125)",'gem','Cũ: đủ120 file trong folder; list51 chưa cập nhật. Mới: roadmap120');
metric('fishNet','Net tiêu đủ 28 cá',"'Ca va chuc phuc'!J35","'Ca va chuc phuc'!K35",'gem','Chi kỳ vọng tới thành công trừ thưởng 1 lần');
metric('repeat','Gem lặp ròng/ngày',flowTotal(0,1),flowTotal(0,2),'gem/ngày','Đã trừ silver/spin mua/revive; chưa trừ mua booster và fish');
for(let t=0;t<3;t++)metric(`supply_${t}`,`${['Storm','Rainbow','Vortex'][t]} miễn phí/ngày`,flowTotal(t+1,1),flowTotal(t+1,2),'cái/ngày','Bao gồm EV silver nếu mua; chưa gồm quà mở khóa');
for(let t=0;t<3;t++)metric(`buy_${t}`,`${['Storm','Rainbow','Vortex'][t]} cần mua/ngày`,`MAX(0,${hv('use_'+t)}-B${sr['supply_'+t]})`,`MAX(0,${hv('use_'+t)}-C${sr['supply_'+t]})`,'cái/ngày','Ngày điển hình sau unlock, tồn kho đầu ngày bằng 0');
metric('purchase','Gem mua booster/ngày',[0,1,2].map(t=>`B${sr['buy_'+t]}*(${ref('hud_price','B')}*${hv('hud_share')}+${ref('price_'+t,'B')}*(1-${hv('hud_share')}))`).join('+'),[0,1,2].map(t=>`C${sr['buy_'+t]}*${ref('price_'+t,'C')}`).join('+'),'gem/ngày','Tự mua phần thiếu, không tính mua lại phần đã nhận');
metric('typical','Net ngày điển hình',`B${sr.repeat}+${hv('wins')}*${ref('reward_normal','B')}-B${sr.purchase}`,`C${sr.repeat}+${hv('wins')}*${ref('reward_normal','C')}-C${sr.purchase}`,'gem/ngày','Giả sử toàn màn Normal và chưa tính fish; xem 30 ngày cho nhịp màn thật');
V(sum,'A25','MÔ PHỎNG 30 NGÀY ĐANG CHỌN');V(sum,'A26','Chế độ');F(sum,'B26',"'Mo phong 30 ngay'!B3".replace(/^/,'='));V(sum,'A27','Hồ sơ');F(sum,'B27',"='Mo phong 30 ngay'!E3");V(sum,'A28','Ví cuối ngày 30');F(sum,'B28',"='Mo phong 30 ngay'!I35");V(sum,'A29','Ví thấp nhất');F(sum,'B29',"=MIN('Mo phong 30 ngay'!I6:I35)");V(sum,'A30','Ngày thiếu gem đầu tiên');F(sum,'B30',"=IF(MIN('Mo phong 30 ngay'!I6:I35)>=0,\"Không thiếu\",MATCH(TRUE,INDEX('Mo phong 30 ngay'!I6:I35<0,0),0))");V(sum,'A31','Level đã qua');F(sum,'B31',"='Mo phong 30 ngay'!C35");V(sum,'A32','Cá hoàn tất kỳ vọng');F(sum,'B32',"=SUM('Mo phong 30 ngay'!Y6:Y35)");
V(sum,'F26','Điều kiện chốt: kiểm tra cả hồ sơ Nhẹ/Đều/Tích cực trước khi áp dụng.');V(sum,'F27','Gem âm là khoảng thiếu cần giảm tiêu hoặc tăng nguồn; không coi là ví khả thi.');V(sum,'F28','Nguồn lặp hiện quá cao từ bonus 200 và nhiều spin/chest ads.');V(sum,'F29','Ưu tiên giảm bonus, giới hạn ads, thống nhất giá HUD/Shop.');V(sum,'F30','Gem revive, gem spin, cá hiếm, reward random gift/task cần code sau duyệt.');
S[sum].getRange('F1:F50').format.columnWidth=90;S[sum].getRange('A1:A50').format.columnWidth=34;S[sum].getRange('B28:B29').conditionalFormats.add('cellIs',{operator:'lessThan',formula:0,format:{fill:'#FCE4D6',font:{color:'#9C0006'}}});
// Operating notes and evidence. Kept distinct from business calculations.
const guide='Huong dan';header(guide,5,['Mục','Nội dung']);const notes=[
['Cách sử dụng','1. Xem Tong quan. 2. Chỉnh cột C Tham so và E:F Phan thuong. 3. Chọn hồ sơ Hanh vi!B3. 4. Chọn chế độ Tham so!B3.'],
['Thêm tính năng','Dùng custom_1..custom_12 trong Dong tien: bật mới=1, nhập gem/booster ròng mỗi lần; nhập tần suất cùng ID ở Hanh vi. Mô phỏng tự cộng.'],
['Giữ mốc cũ','Cột hiện tại lấy từ snapshot, không dùng save test làm số dư khởi đầu; thêm version trước khi thay baseline.'],
['Mô phỏng','Một người mới chơi 30 ngày, số màn thắng mỗi ngày cố định, không mô phỏng thất bại ngẫu nhiên; revive/booster đã nằm trong hành vi.'],
['Booster','Tồn kho chuyển ngày sau; dùng phần quà trước, mua phần thiếu. Số lẻ là kỳ vọng, không phải giao dịch nửa booster.'],
['Chúc phúc','Tỷ trọng fish_share cá mới mở được thử đến thành công và claim ngay trong ngày. Cá không tham gia không tự thử lại; không tính reward vô hạn.'],
['Quà tutorial','Code chỉ tặng khi tồn kho bằng0 trước tutorial. Không cộng thêm vào dự báo vì đã có3 quà unlock mỗi loại; nếu chạy đường khác cần kiểm chứng.'],
['HUD mua','Hiện mọi loại100 khi ads không sẵn sàng; dùng hud_share để pha giá HUD/Shop. Đề xuất thống nhất100/120/150.'],
['Ads HUD','Hiện không cap; đề xuất cap tổng1 booster/ngày. Tần suất là số ads thực hiện, không suy ra từ win rate.'],
['Pass','Hiện passActive không expiry. Đề xuất30ngày,100gem/ngày; model30 ngày giả định mua từ ngày1, chưa tính lại giá tiền thật.'],
['Rủi ro save','SaveService.Load có thể cấp lại startGems khi gem<=0 và level<=1. Không coi là nguồn hợp lệ trong model.'],
['Lệch enum','Unity xác nhận L1 Bonus15, L6 Normal30; ý đồ roadmap ngược lại. Cần sửa migration/label sau khi duyệt, không tự đổi ở đây.'],
['Mức độ triển khai','Chưa có gem revive, gem spin, RareFish reward type; daily task/gift hiện chưa random reward độc lập; các mục đề xuất cần triển khai sau duyệt.'],
['Thưởng màn','ProgressService ưu tiên level.rewardGems>0, rồi mới RemoteKeys.RewardFor; cả hai nhân reward_multiplier. Không sửa EconomyConfig một mình.'],
['Giới hạn dự báo','600màn cho30ngày tối đa20win/ngày. Dùng đủ120 file đã có; sau120 dùng template31–50 cho cả hai. List hiện mới gắn51 nên runtime chưa chạy theo model đủ120.'],
['Telemetry cần thu','Theo D1/D7/D30: gem earn/spend theo placement, median/P10/P90 ví, số lần hết gem, booster tồn/dùng, revive, ads claim, fish attempts.'],
['Ngưỡng playtest','Đề xuất hồ sơ Đều không thiếu gem kéo dài; hồ sơ Nhẹ có thể tích lũy; hồ sơ Tích cực thiếu có chủ đích nhưng phải có đường chơi lại miễn phí.'],
['Nguồn Unity','MCP Unity_RunCommand snapshot trong Editor ngày03/11/2026, project D:/ProjectLearn3D/bento, không Play.'],
['Nguồn code','Assets/CarpFlow/Scripts/Runtime/{Core,Meta,UI,RemoteConfig}; tham số hiện tại trong Assets/CarpFlow/Data.'],
['Roadmap','https://docs.google.com/spreadsheets/d/1L8HsrjSYbSjsjDgPcVwfCBt493Ado3BHqTNjza1nHQY/edit'],
['GDD cũ','https://docs.google.com/document/d/1KiSJ10eK4obx5suYo14YrmAYvaryGsgA0J9qkuK9TQU/edit'],
['Ưu tiên nguồn','Hiện tại theo Unity/code; đề xuất reward theo roadmap120: Normal15–20,Hard25–30,Bonus30–35,Boss50–60. GDD50–150 là bản cũ.'],
];block(guide,'A6',notes);S[guide].getRange('B1:B40').format.columnWidth=145;S[guide].getRange('A6:B35').format.wrapText=true;S[guide].getRange('A6:B35').format.rowHeight=45;
// Bounds keep input changes within the documented model.
S[beh].dataValidations.add({range:`B${br.wins}:D${br.wins}`,rule:{type:'whole',operator:'between',formula1:0,formula2:20}});
for(const id of ['hud_share','fish_share','bonus','pass','gift'])S[beh].dataValidations.add({range:`B${br[id]}:D${br[id]}`,rule:{type:'decimal',operator:'between',formula1:0,formula2:1}});
for(const n of ['Dong tien','Phan thuong'])S[n].freezePanes.freezeColumns(2);
// Formula-driven reward types remain editable when a pool is extended or repurposed.
V(pool,'B5','Loại đề xuất');V(pool,'R5','Loại hiện tại');
V(beh,'D5','Chi mạnh');V(beh,'D3','1 = Nhẹ, 2 = Đều, 3 = Chi mạnh');
F(sim,'E3',`=CHOOSE('Hanh vi'!B3,"Nhẹ","Đều","Chi mạnh")`);
for(let t=0;t<3;t++)V(sum,`A${sr['supply_'+t]}`,`${['Storm','Rainbow','Vortex'][t]} nhận/ngày`);
V(guide,'A29','No Ads');V(guide,'B29','No Ads $2.99 trong catalog không thưởng gem. Dragon Pass giá nhãn $4.99, cần triển khai expiry30ngày; giá store thực có thể khác.');
V(guide,'A30','Cá hiếm Spin');V(guide,'B30','Đề xuất1%/lượt. Chưa đổi cá hiếm thành gem; cần chốt xử lý trùng cá trước triển khai. Không nhầm với Rainbow booster.');
V(guide,'A31','Hồ sơ Chi mạnh');V(guide,'B31','Đây là stress test gồm spin mua, silver và nhiều revive, không đại diện mọi người chơi12màn/ngày. Ví âm thể hiện chi tiêu giả định không tự duy trì được.');
S[fish].getRange('A6:A33').setNumberFormat('0');S[fish].getRange('C6:C33').setNumberFormat('0');S[lev].getRange('K6:M605').setNumberFormat('0');
for(let r=6;r<rr;r++)F(pool,`H${r}`,`=IF(SUMIFS($F$6:$F$65,$A$6:$A$65,A${r})=0,"Thiếu weight",F${r}/SUMIFS($F$6:$F$65,$A$6:$A$65,A${r}))`);
S[pool].dataValidations.add({range:`E6:F${rr-1}`,rule:{type:'decimal',operator:'between',formula1:0,formula2:100000}});
for(let r=6;r<rr;r++){for(let t=0;t<4;t++){F(pool,`${String.fromCharCode(73+t*2)}${r}`,`=IF(R${r}="${typeNames[t]}",C${r}*G${r},0)`);F(pool,`${String.fromCharCode(74+t*2)}${r}`,`=IF(B${r}="${typeNames[t]}",E${r}*H${r},0)`);}F(pool,`Q${r}`,`=IF(B${r}="RareFish",E${r}*H${r},0)`);}
S[pool].getRange(`S5:S${rr-1}`).clear({applyTo:'contents'});
V(sim,'Z5','Ngày thiếu hoặc999');for(let r=6;r<=35;r++)F(sim,`Z${r}`,`=IF(I${r}<0,A${r},999)`);
// HUD ads can grant only while inventory is empty and the booster is unlocked.
for(let t=0;t<3;t++){
const flowRow=flows.find(x=>x.id===`hud_ad_${t}`).r;
const oldAd=`'Dong tien'!L${flowRow}`,newAd=`'Dong tien'!M${flowRow}`;
for(const m of [1,2]){const col=m===1?'B':'C';F(sum,`${col}${sr['supply_'+t]}`,`=${flowTotal(t+1,m)}-${m===1?oldAd:newAd}+MIN(${m===1?oldAd:newAd},MAX(0,${hv('use_'+t)}-(${flowTotal(t+1,m)}-${m===1?oldAd:newAd})))`);}
for(let r=6;r<=35;r++){const [a,b,c,e,z]=usedCols[t];const rawCol=['AA','AB','AC'][t],adCol=['AD','AE','AF'][t];const gifts=r===6?`IF(C${r}+1>=${ref('unlock_'+t)},${ref('gift_'+t)},0)`:`IF(AND(B${r}<${ref('unlock_'+t)},C${r}+1>=${ref('unlock_'+t)}),${ref('gift_'+t)},0)`;
F(sim,`${rawCol}${r}`,`=CHOOSE('Tham so'!$B$3,${flowTotal(t+1,1)}-${oldAd},${flowTotal(t+1,2)}-${newAd})+${gifts}`);
F(sim,`${adCol}${r}`,`=MIN(CHOOSE('Tham so'!$B$3,${oldAd},${newAd}),MAX(0,${c}${r}-${a}${r}-${rawCol}${r}))`);F(sim,`${b}${r}`,`=${rawCol}${r}+${adCol}${r}`);
}V(sim,`${['AA','AB','AC'][t]}5`,`${['Storm','Rainbow','Vortex'][t]} trước HUD`);V(sim,`${['AD','AE','AF'][t]}5`,`${['Storm','Rainbow','Vortex'][t]} HUD ad thật`);
}
F(sum,'B30',`=IF(MIN('Mo phong 30 ngay'!Z6:Z35)=999,"Không thiếu",MIN('Mo phong 30 ngay'!Z6:Z35))`);
wb.recalculate();
console.log((await wb.inspect({kind:'table',range:"'Tong quan'!A6:D21",tableMaxRows:18,tableMaxCols:4,include:'values,formulas'})).ndjson);
console.log((await wb.inspect({kind:'match',searchTerm:'#REF!|#DIV/0!|#VALUE!|#NAME\\?|#NUM!|#SPILL!',options:{useRegex:true,maxResults:30}})).ndjson);
const results=[];for(const mode of [1,2])for(const profile of [1,2,3]){V(param,'B3',mode);V(beh,'B3',profile);wb.recalculate();results.push({mode,profile,end:S[sim].getRange('I35').values[0][0],minimum:S[sum].getRange('B29').values[0][0],fish:S[sum].getRange('B32').values[0][0]});}
V(param,'B3',2);V(beh,'B3',2);wb.recalculate();console.log('CASES',JSON.stringify(results));
if(Math.abs(S[fish].getRange('J35').values[0][0]-1085)>1e-6)throw new Error('Fish baseline mismatch');
if(Math.abs(S[sum].getRange(`B${sr.bronzeGem}`).values[0][0]-25)>1e-6)throw new Error('Bronze EV mismatch');
// Verify adding a generic feature reaches the active forecast and restores correctly.
const baseline=S[sim].getRange('I35').values[0][0];V(flow,`C${customStart}`,1);V(flow,`E${customStart}`,10);V(beh,`C${br.custom_1}`,1);wb.recalculate();const changed=S[sim].getRange('I35').values[0][0];if(Math.abs(changed-baseline-300)>1e-5)throw new Error('Custom feature propagation');V(flow,`C${customStart}`,0);F(flow,`E${customStart}`,'=0');V(beh,`C${br.custom_1}`,0);wb.recalculate();
await fs.writeFile(`${dir}/model-cases.json`,JSON.stringify({results,cells,br,bounds,flowEnd},null,2));
for(const [n,range] of [['Tong quan','A5:F21'],['Tham so','A5:H13'],['Mo phong 30 ngay','A5:I14'],['Dong tien','A5:N12'],['Phan thuong','A5:J13'],['Hanh vi','A5:F17'],['Ca va chuc phuc','A5:L14'],['Du lieu man','K5:Q16'],['Huong dan','A5:B12']]){const img=await wb.render({sheetName:n,range,scale:1.1,format:'png'});await fs.writeFile(`${dir}/v2-${n}.png`,new Uint8Array(await img.arrayBuffer()));}
await (await SpreadsheetFile.exportXlsx(wb)).save(`${dir}/Carp_Flow_Economy_Manager.xlsx`);
// Export exact values/formulas to enable in-place native Sheets updates after review of existing metadata.
const model=[];for(const n of names){const s=S[n];const used=s.getUsedRange();model.push({name:n,values:used.values,formulas:used.formulas});}await fs.writeFile(`${dir}/model-grid.json`,JSON.stringify(model));
