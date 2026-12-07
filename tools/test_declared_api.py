from check_declared_api import verify
ids={'A':['T:A','M:A.X','M:A.#ctor']}; refs={'T:A':'a','M:A.X':'a#x'}; exceptions={'A':{'M:A.#ctor':'known default constructor'}}
assert verify(ids,refs,exceptions,['A']) == ([],2,1)
assert verify({'A':ids['A']+['M:A.New']},refs,exceptions,['A'])[0]
assert verify(ids,{'T:A':'a'},exceptions,['A'])[0]
assert verify({'A':['T:A','M:A.X']},refs,exceptions,['A'])[0]
assert verify({},refs,exceptions,['A'])[0]
print('PASS: declared-API gate rejects new omissions, missing links, stale exceptions, missing assemblies')
