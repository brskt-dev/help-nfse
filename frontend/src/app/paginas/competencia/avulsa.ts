import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { Ambiente } from '../../core/ambiente';
import { Api } from '../../core/api';
import { deslocarMes, documento, mensagemErro, opcoesMesReferencia, textoParaValor } from '../../core/formato';
import { CenarioSimulacao, ClienteResumo, ServicoResumo } from '../../core/modelos';
import { CENARIOS } from '../../core/rotulos';
import { ClienteDialog } from '../cadastros/cliente-dialog';
import { ServicoDialog } from '../cadastros/servico-dialog';
import { TextoVariavel } from '../../compartilhado/texto-variavel';
import { MesAno } from '../../core/variaveis';

/** Nota avulsa: escolhe cliente e serviço do cadastro; nada precisa ser redigitado. */
@Component({
  selector: 'app-avulsa',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatIconModule, TextoVariavel],
  template: `
    <header mat-dialog-title class="dlg-topo">
      <div class="titulos">
        <h2>Nota avulsa</h2>
        <p>Nota única, só em {{ data.rotulo }}. Entra como pendente.</p>
      </div>
      <button mat-icon-button mat-dialog-close class="fechar" aria-label="Fechar"><mat-icon>close</mat-icon></button>
    </header>
    <mat-dialog-content>
      <form [formGroup]="form" id="form-avulsa" (ngSubmit)="salvar()" class="grade">
        <div class="campo c-6">
          <div class="rotulo-linha">
            <label for="av-cliente">Cliente</label>
            <button type="button" class="acao-rotulo" (click)="novoCliente()"><mat-icon>add</mat-icon> Novo</button>
          </div>
          <select id="av-cliente" formControlName="clienteId">
            <option [ngValue]="null" disabled>Selecione o cliente</option>
            @for (c of clientes(); track c.id) {
              <option [ngValue]="c.id">{{ c.nome }} — {{ doc(c.documento) }}</option>
            }
          </select>
        </div>
        <div class="campo c-6">
          <div class="rotulo-linha">
            <label for="av-servico">Serviço</label>
            <button type="button" class="acao-rotulo" (click)="novoServico()"><mat-icon>add</mat-icon> Novo</button>
          </div>
          <select id="av-servico" formControlName="servicoCatalogoId">
            <option [ngValue]="null" disabled>Selecione o serviço</option>
            @for (s of servicos(); track s.id) {
              <option [ngValue]="s.id">{{ s.nome }}</option>
            }
          </select>
        </div>
        <div class="campo c-4">
          <label for="av-valor">Valor</label>
          <span class="com-prefixo">
            <span class="prefixo">R$</span>
            <input id="av-valor" formControlName="valor" inputmode="decimal" placeholder="0,00" class="nums" />
          </span>
        </div>
        <div class="campo c-4">
          <label for="av-ref">Mês do serviço</label>
          <select id="av-ref" formControlName="mesReferencia">
            @for (o of opcoesMes; track o.valor) {
              <option [ngValue]="o.valor">{{ o.rotulo }}</option>
            }
          </select>
        </div>
        @if (ambiente.simulacao()) {
          <div class="campo c-4">
            <label for="av-cenario">Cenário de simulação</label>
            <select id="av-cenario" formControlName="cenarioSimulacao">
              @for (c of cenarios; track c.valor) {
                <option [ngValue]="c.valor">{{ c.rotulo }}</option>
              }
            </select>
          </div>
        }
        <app-texto-variavel
          [controle]="form.get('descricao')"
          rotulo="Descrição própria"
          [opcional]="true"
          [linhas]="2"
          [placeholder]="servicoEscolhido()?.descricao ?? 'Usa a descrição do serviço'"
          [emissao]="emissao"
          [referencia]="referencia()"
          [mostrarDica]="false"
        />
      </form>
      @if (erros().length) {
        <div class="erros-form" role="alert">
          <mat-icon class="i-18">error</mat-icon>
          <ul>
            @for (e of erros(); track e) {
              <li>{{ e }}</li>
            }
          </ul>
        </div>
      }
    </mat-dialog-content>
    <mat-dialog-actions>
      <button mat-stroked-button mat-dialog-close type="button">Cancelar</button>
      <button mat-flat-button type="submit" form="form-avulsa" [disabled]="salvando()">Adicionar nota</button>
    </mat-dialog-actions>
  `,
  styles: `
    .erros-form {
      margin-top: 16px;
    }
  `,
})
export class AvulsaDialog implements OnInit {
  protected readonly data = inject<{ competenciaId: number; rotulo: string; ano: number; mes: number }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<AvulsaDialog>);
  private readonly api = inject(Api);
  protected readonly ambiente = inject(Ambiente);
  private readonly fb = inject(FormBuilder);
  private readonly dialog = inject(MatDialog);
  protected readonly cenarios = CENARIOS;
  protected readonly doc = documento;
  protected readonly opcoesMes = opcoesMesReferencia(this.data.ano, this.data.mes);
  private readonly mesAnterior = deslocarMes(this.data.ano, this.data.mes, -1);
  protected readonly clientes = signal<ClienteResumo[]>([]);
  protected readonly servicos = signal<ServicoResumo[]>([]);
  protected readonly erros = signal<string[]>([]);
  protected readonly salvando = signal(false);
  protected readonly form = this.fb.group({
    clienteId: [null as number | null],
    servicoCatalogoId: [null as number | null],
    descricao: [''],
    valor: [''],
    cenarioSimulacao: ['Sucesso' as CenarioSimulacao],
    mesReferencia: [`${this.mesAnterior.ano}-${String(this.mesAnterior.mes).padStart(2, '0')}-01`],
  });
  private readonly servicoId = signal<number | null>(null);
  protected readonly emissao: MesAno = { ano: this.data.ano, mes: this.data.mes };
  private readonly refIso = signal(this.form.controls.mesReferencia.value ?? '');
  protected readonly referencia = computed<MesAno>(() => {
    const [ano, mes] = this.refIso().split('-').map(Number);
    return { ano, mes };
  });
  protected readonly servicoEscolhido = computed(() => this.servicos().find((s) => s.id === this.servicoId()));

  constructor() {
    this.form.controls.servicoCatalogoId.valueChanges.subscribe((v) => this.servicoId.set(v));
    this.form.controls.mesReferencia.valueChanges.subscribe((v) => this.refIso.set(v ?? ''));
  }

  ngOnInit(): void {
    this.api.clientes(false).subscribe((l) => this.clientes.set(l));
    this.api.servicos(false).subscribe((l) => this.servicos.set(l));
  }

  protected novoCliente(): void {
    this.dialog
      .open(ClienteDialog, { data: { id: null }, width: '760px', autoFocus: false })
      .afterClosed()
      .subscribe((c) => {
        if (!c) return;
        this.api.clientes(false).subscribe((l) => {
          this.clientes.set(l);
          this.form.patchValue({ clienteId: c.id });
        });
      });
  }

  protected novoServico(): void {
    this.dialog
      .open(ServicoDialog, { data: { id: null }, width: '820px', autoFocus: false })
      .afterClosed()
      .subscribe((s) => {
        if (!s) return;
        this.api.servicos(false).subscribe((l) => {
          this.servicos.set(l);
          this.form.patchValue({ servicoCatalogoId: s.id });
        });
      });
  }

  protected salvar(): void {
    const v = this.form.getRawValue();
    if (!v.clienteId || !v.servicoCatalogoId) {
      this.erros.set(['Selecione o cliente e o serviço.']);
      return;
    }
    const valor = textoParaValor(v.valor);
    if (valor !== null && Number.isNaN(valor)) {
      this.erros.set(['Valor inválido. Use o formato 1.234,56.']);
      return;
    }
    this.salvando.set(true);
    this.api
      .criarAvulsa(this.data.competenciaId, {
        identificacao: null,
        clienteId: v.clienteId,
        servicoCatalogoId: v.servicoCatalogoId,
        descricao: v.descricao || null,
        informacoesComplementares: null,
        valor,
        cenarioSimulacao: v.cenarioSimulacao,
        mesReferencia: v.mesReferencia,
      })
      .subscribe({
        next: () => this.ref.close(true),
        error: (e) => {
          const m = mensagemErro(e);
          this.erros.set([m.titulo, ...m.erros]);
          this.salvando.set(false);
        },
      });
  }
}
