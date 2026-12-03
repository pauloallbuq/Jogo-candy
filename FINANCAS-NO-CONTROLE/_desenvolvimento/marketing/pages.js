const pages = {
'01-capa': {w:1080,h:1080,html:`
<div class="page" style="width:1080px;height:1080px;padding:64px">
 <div class="tag">Planilha financeira · Excel e Google Sheets</div>
 <h1 style="margin-top:28px">Finanças no<br>Controle</h1>
 <p class="lead" style="margin-top:20px;max-width:400px">Organize salário, contas e dívidas em um painel simples — sem precisar entender de planilhas.</p>
 <div style="position:absolute;left:64px;top:520px;width:300px">
   <div class="chk"><b>✓</b>Painel automático</div><div class="chk"><b>✓</b>Organizador de dívidas</div>
   <div class="chk"><b>✓</b>Simulador bola de neve × avalanche</div><div class="chk"><b>✓</b>Versão para celular</div>
 </div>
 <div style="position:absolute;right:-120px;top:330px;width:720px" class="laptop"><div class="screen" style="height:520px;overflow:hidden"><img src="Painel.png" style="width:100%"></div></div>
 <div style="position:absolute;right:-110px;top:872px;width:800px" class="base"></div>
 <div class="foot"><span>Dados de exemplo fictícios</span><span>FINANÇAS NO CONTROLE</span></div>
</div>`},
'02-o-que-voce-recebe': {w:1080,h:1080,html:`
<div class="page" style="width:1080px;height:1080px;padding:64px">
 <div class="tag">O que você recebe</div>
 <h2 style="margin:20px 0 26px">10 módulos que funcionam juntos</h2>
 <div class="grid" style="grid-template-columns:1fr 1fr 1fr">
  ${[["▦","Painel","Saldo, receitas, despesas e alertas do mês."],["✓","Diagnóstico","Indicadores e sugestões a partir dos seus números."],["↑","Receitas","Salário, extras, freelas e comissões."],
     ["↓","Despesas","Por categoria, com status pago ou pendente."],["◎","Dívidas","Parcelas, juros, atrasos e progresso de quitação."],["⇅","Simulador","Bola de neve × avalanche com seus dados."],
     ["▤","Calendário","O que vence e o que entra, dia a dia."],["★","Metas","Reserva, viagem, compras: quanto guardar por mês."],["30","Desafio 30 Dias","Checklist guiado semana a semana."]]
     .map(([i,t,d])=>`<div class="card"><div class="ic">${i}</div><h3>${t}</h3><p>${d}</p></div>`).join("")}
 </div>
 <div class="card" style="margin-top:18px;display:flex;gap:22px;align-items:center"><div class="ic" style="margin:0">▧</div><div><h3>Relatórios</h3><p>Resumo mensal, 12 meses, categorias e comparação com o mês anterior — prontos para imprimir ou salvar em PDF.</p></div></div>
 <div class="foot"><span>Funciona no Excel (computador e celular) e no Google Sheets</span><span>FINANÇAS NO CONTROLE</span></div>
</div>`},
'03-dividas': {w:1080,h:1080,html:`
<div class="page" style="width:1080px;height:1080px;padding:64px">
 <div class="tag">Dívidas sob controle</div>
 <h2 style="margin:24px 0 14px">Veja quanto falta, o que atrasou e por onde começar</h2>
 <p class="lead">Cadastre cada dívida uma vez. As parcelas entram sozinhas no painel e no calendário.</p>
 <div class="shot" style="position:absolute;left:64px;right:-260px;top:400px"><img src="Dívidas.png"></div>
 <div class="shot" style="position:absolute;left:64px;width:560px;top:690px;height:330px"><img src="Simulador.png" style="margin-top:-118px"></div>
 <div style="position:absolute;left:660px;top:700px;width:360px">
  <div class="chk"><b>1</b>Bola de neve: quita primeiro a menor dívida</div>
  <div class="chk"><b>2</b>Avalanche: quita primeiro os maiores juros</div>
  <div class="chk"><b>=</b>Compare meses e juros estimados</div>
 </div>
 <div class="foot"><span>Simulação baseada nos dados informados. Não é garantia de resultado.</span><span>Dados fictícios</span></div>
</div>`},
'04-celular': {w:1080,h:1080,html:`
<div class="page" style="width:1080px;height:1080px;padding:64px">
 <div class="tag">No celular também</div>
 <h2 style="margin:24px 0 16px;max-width:520px">Uma aba feita para a tela do celular</h2>
 <p class="lead" style="max-width:500px">Cards empilhados, textos grandes, botões fáceis de tocar e listas suspensas para preencher sem digitar.</p>
 <div style="margin-top:36px;max-width:480px">
  <div class="chk"><b>✓</b>Saldo e disponível do mês</div><div class="chk"><b>✓</b>Contas atrasadas e a vencer</div>
  <div class="chk"><b>✓</b>Atalhos para lançar receitas e despesas</div><div class="chk"><b>✓</b>Excel app e Google Sheets app</div>
 </div>
 <div class="phone" style="position:absolute;right:90px;top:120px;width:390px;height:820px"><div class="screen" style="height:788px"><img src="Celular.png" style="width:100%"></div></div>
 <div class="foot"><span>Dados de exemplo fictícios</span><span>FINANÇAS NO CONTROLE</span></div>
</div>`},
'05-calendario-diagnostico': {w:1080,h:1080,html:`
<div class="page" style="width:1080px;height:1080px;padding:64px">
 <div class="tag">Rotina simples</div>
 <h2 style="margin:24px 0 14px">Saiba o que vence e como está sua saúde financeira</h2>
 <div class="shot" style="position:absolute;left:64px;top:330px;width:560px;height:640px"><img src="Calendário.png"></div>
 <div class="shot" style="position:absolute;left:560px;top:420px;width:460px;height:560px"><img src="Diagnóstico.png" style="margin-top:-340px"></div>
 <div class="foot"><span>Sem rótulos constrangedores: indicadores e sugestões práticas</span><span>Dados fictícios</span></div>
</div>`},
'06-banner': {w:1600,h:900,html:`
<div class="page" style="width:1600px;height:900px;padding:80px">
 <div class="tag">Planilha · Excel e Google Sheets · Celular</div>
 <h1 style="margin-top:30px;font-size:76px">Finanças no Controle</h1>
 <p class="lead" style="margin-top:20px;max-width:620px">O sistema de organização financeira pessoal para quem quer saber para onde vai o dinheiro, organizar as dívidas e acompanhar a evolução — mês a mês.</p>
 <div style="margin-top:34px;max-width:620px;display:grid;grid-template-columns:1fr 1fr;column-gap:20px">
   <div class="chk"><b>✓</b>Painel automático</div><div class="chk"><b>✓</b>Diagnóstico</div>
   <div class="chk"><b>✓</b>Dívidas + simulador</div><div class="chk"><b>✓</b>Calendário e metas</div>
   <div class="chk"><b>✓</b>Desafio 30 Dias</div><div class="chk"><b>✓</b>Relatórios para imprimir</div>
 </div>
 <div style="position:absolute;right:-60px;top:110px;width:780px" class="laptop"><div class="screen" style="height:560px;overflow:hidden"><img src="Painel.png" style="width:100%"></div></div>
 <div style="position:absolute;right:-50px;top:688px;width:860px" class="base"></div>
 <div class="phone" style="position:absolute;right:620px;top:420px;width:230px;height:470px;padding:10px;border-radius:34px"><div class="screen" style="height:450px;border-radius:26px"><img src="Celular.png" style="width:100%"></div></div>
 <div class="foot" style="left:80px;right:80px"><span>Dados de exemplo fictícios</span><span>FINANÇAS NO CONTROLE</span></div>
</div>`},
};
module.exports = pages;
