"""Prepare independent, editable forecast formulas for Machinations Registers."""
from pathlib import Path
import json

ROOT = Path(__file__).parent
schedule = json.loads((ROOT / 'machinations-forecast-native-spec.json').read_text(encoding='utf-8'))

shared = {
    'startGem': 200, 'winsPerDay': 8, 'freeSpin': 1, 'adSpin': 1, 'paidSpin': 0,
    'tasks': 4, 'taskBonusClaim': 1, 'gift': 1, 'bronze': 1, 'silver': 0,
    'passActive': 0, 'passReward': 100, 'passDays': 30, 'firstRevive': 0.5,
    'secondRevive': 0.1, 'hudPriceShare': 0.5, 'fishShare': 0.7, 'extraGemNetPerDay': 0,
    **dict.fromkeys(['iap500', 'iap1200', 'iap3200', 'iap7000', 'iap16000'], 0)
}
modules = {}
for is_proposal, key in enumerate(['baseline', 'proposal']):
    prefix = 'new' if is_proposal else 'old'
    new = bool(is_proposal)
    params = dict(zip(['normalGem','hardGem','bossGem','bonusGem'], [18,28,55,33] if new else [15,25,50,30]))
    params.update(
        adSpinCap=1 if new else 3, paidSpinCap=3 if new else 0,
        bronzeCap=1 if new else 3, bonusGemAllTasks=20 if new else 200,
        paidSpinCost=80 if new else 0, silverCost=120 if new else 300,
        reviveFirstCost=100 if new else 0, reviveSecondCost=150 if new else 0,
        monoCost=30 if new else 20, monoChance=0.5, monoReward=20,
        biCost=50 if new else 30, biChance=0.5 if new else 0.4, biReward=30
    )
    vectors = {
        'spin': [15.8,.17,.13,.09] if new else [8150/155,15/155,12/155,10/155],
        'task': [13.5,.17,.17,.16] if new else [360/7,1/7,1/7,0],
        'gift': [15,.17,.17,.16] if new else [30,0,0,0],
        'bronze': [18,.4,0,0] if new else [25,.5,0,0],
        'silver': [6,.30,.25,.15] if new else [0,1/3,1/3,1/3],
    }
    freq = {
        'spin': f'(min(freeSpin,1)+min(adSpin,{prefix}AdSpinCap)+min(paidSpin,{prefix}PaidSpinCap))',
        'task': 'min(tasks,4)', 'gift': 'min(gift,1)',
        'bronze': f'min(bronze,{prefix}BronzeCap)', 'silver': 'silver'
    }
    registers = []
    def reg(label, formula, inputs=()):
        registers.append(dict(label=label, formula=formula, inputs=list(inputs)))
    reg('Ngày mô phỏng', 'min(30,max(0,floor(a)))', ['EV ngày'])
    reg('Số màn đã thắng', 'a*min(20,max(1,floor(winsPerDay)))', ['Ngày mô phỏng'])
    for name, arr in zip(['Normal','Hard','Boss','Bonus'], schedule['prefixCounts'][key]):
        # Math.js uses one-based matrix indices. Keep the 120 authored levels separate from repeats 31–50.
        a = json.dumps(arr, separators=(',', ':'))
        loop_gain = arr[50] - arr[30]
        reg('Màn '+name, f'a<=120 ? {a}[a+1] : {arr[120]}+floor((a-120)/20)*{loop_gain}+{a}[31+mod(a-120,20)]-{arr[30]}', ['Số màn đã thắng'])
    reg('Gem thắng màn lũy kế', '+'.join(f'{v}*{prefix}{p}' for v,p in zip('abcd',['NormalGem','HardGem','BossGem','BonusGem'])), ['Màn Normal','Màn Hard','Màn Boss','Màn Bonus'])
    for pool, vector in vectors.items():
        for t, item in enumerate(['Gem','Storm','Rainbow','Vortex']):
            params[pool+'EV'+item] = vector[t]
    def expected(item):
        return '+'.join(f'{f}*{prefix}{pool.capitalize()}EV{item}' for pool,f in freq.items())
    reg('Gem lặp ròng mỗi ngày', expected('Gem') + f'+(tasks>=4 ? taskBonusClaim*{prefix}BonusGemAllTasks : 0)'
        f'-min(paidSpin,{prefix}PaidSpinCap)*{prefix}PaidSpinCost-silver*{prefix}SilverCost'
        f'-firstRevive*{prefix}ReviveFirstCost-secondRevive*{prefix}ReviveSecondCost'
        '+500*iap500+1200*iap1200+3200*iap3200+7000*iap7000+16000*iap16000+extraGemNetPerDay')
    reg('Chi chúc phúc lũy kế',
        f'fishShare*((2*(a>=1)+(a>=2)+(a>=4)+(a>=7)+(a>=10)+(a>=12))*({prefix}MonoCost/{prefix}MonoChance-{prefix}MonoReward)'
        f'+min(21,max(0,floor((a-16)/5)+1))*({prefix}BiCost/{prefix}BiChance-{prefix}BiReward))', ['Số màn đã thắng'])
    for item, threshold, use, price in zip(['Storm','Rainbow','Vortex'],[5,10,15],[3.3,2.2,1.4],[100,120,150]):
        shared.update({item+'Unlock':threshold, item+'Use':use, item+'Gift':3, item+'Ad':.3})
        params[item+'Price'] = price
        reg(item+' quà mỗi ngày', expected(item))
        reg(item+' ngày mở', f'max(1,ceil(({item}Unlock-1)/min(20,max(1,floor(winsPerDay)))))')
        reg(item+' kho ngày mở', f'(a-1)*b+{item}Gift', [item+' ngày mở',item+' quà mỗi ngày'])
        reg(item+' thiếu mỗi ngày', f'{item}Use-a', [item+' quà mỗi ngày'])
        ad = f'{item}Ad'
        if new:
            ad = f'({ad}/max(1,StormAd+RainbowAd+VortexAd))'
        reg(item+' số ngày đã mở', 'max(0,a-b+1)', ['Ngày mô phỏng',item+' ngày mở'])
        reg(item+' số ngày tồn kho đủ', 'b>0 ? floor(a/b) : 0', [item+' kho ngày mở',item+' thiếu mỗi ngày'])
        reg(item+' mua lũy kế',
            f'(a<=b or d<=0) ? 0 : max(0,d*(b+1)-c-{ad})+max(0,a-b-1)*max(0,d-{ad})',
            [item+' số ngày đã mở',item+' số ngày tồn kho đủ',item+' kho ngày mở',item+' thiếu mỗi ngày'])
        reg(item+' tồn cuối ngày', 'a<=0 ? b*c : max(0,d-a*e)',
            [item+' số ngày đã mở','Ngày mô phỏng',item+' quà mỗi ngày',item+' kho ngày mở',item+' thiếu mỗi ngày'])
    prices = [f'{prefix}{item}Price' for item in ['Storm','Rainbow','Vortex']]
    if not new:
        prices = [f'({p}*(1-hudPriceShare)+100*hudPriceShare)' for p in prices]
    reg('Gem mua booster lũy kế', '+'.join(f'{k}*{price}' for k,price in zip('abc',prices)),
        [item+' mua lũy kế' for item in ['Storm','Rainbow','Vortex']])
    pass_time = 'min(a,passDays)' if new else 'a'
    reg('Ví gem cuối ngày', f'startGem+b+a*c-d-e+passReward*passActive*{pass_time}',
        ['Ngày mô phỏng','Gem thắng màn lũy kế','Gem lặp ròng mỗi ngày','Chi chúc phúc lũy kế','Gem mua booster lũy kế'])
    modules[key] = {
        'parameters': {prefix+k[0].upper()+k[1:]:v for k,v in params.items()},
        'registers': registers,
        'day30Target': schedule['day30Targets'][key],
    }

(ROOT/'CarpFlow_Machinations_forecast_formulas.json').write_text(json.dumps(
    {'sharedParameters':shared,'models':modules}, ensure_ascii=False, indent=2), encoding='utf-8')
print(f"{sum(len(m['registers']) for m in modules.values())} Register specifications")
