import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Api } from '../../core/api';
import { deslocarMes, documento, mensagemErro, opcoesMesReferencia, textoParaValor } from '../../core/formato';
import { CenarioSimulacao, ClienteResumo, ServicoResumo } from '../../core/modelos';
import { CENARIOS } from '../../core/rotulos';
import { ClienteDialog } from '../cadastros/cliente-dialog';
import { ServicoDialog } from '../cadastros/servico-dialog';

/** Nota avulsa: escolhe cliente e serviço do cadastro; nada precisa ser redigitado. */
@Component({
  selector: 'app-avulsa',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
  template: `
    <h2 mat-dialog-title>Nota avulsa — emissão {{ data.rotulo }}</h2>
    <mat-dialog-content>
      <p class="suave pequeno">Nota sem recorrência, apenas neste mês de emissão. Nasce como Pendente.</p>
      <form [formGroup]="form" id="form-avulsa" (ngSubmit)="salvar()">
        <div class="escolha">
          <mat-form-field>
            <mat-label>Cliente</mat-label>
            <mat-select formControlName="clienteId">
              @for (c of clientes(); track c.id) {
                <mat-option [value]="c.id">{{ c.nome }} — {{ doc(c.documento) }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <button mat-stroked-button type="button" (click)="novoCliente()"><mat-icon>person_add</mat-icon> Novo</button>
        </div>
        <div class="escolha">
          <mat-form-field>
            <mat-label>Serviço</mat-label>
            <mat-select formControlName="servicoCatalogoId">
              @for (s of servicos(); track s.id) {
                <mat-option [value]="s.id">{{ s.nome }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <button mat-stroked-button type="button" (click)="novoServico()"><mat-icon>add</mat-icon> Novo</button>
        </div>
        <div class="grade-form">
          <mat-form-field class="largo">
            <mat-label>Descrição (opcional)</mat-label>
            <textarea matInput formControlName="descricao" rows="2" [placeholder]="servicoEscolhido()?.descricao ?? ''"></textarea>
            <mat-hint>Vazio: usa a descrição padrão do serviço</mat-hint>
          </mat-form-field>
          <mat-form-field>
            <mat-label>Valor (R$)</mat-label>
            <input matInput formControlName="valor" inputmode="decimal" placeholder="0,00" />
          </mat-form-field>
          <mat-form-field>
            <mat-label>Mês de referência do serviço</mat-label>
            <mat-select formControlName="mesReferencia">
              @for (o of opcoesMes; track o.valor) {
                <mat-option [value]="o.valor">{{ o.rotulo }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field>
            <mat-label>Cenário de simulação</mat-label>
            <mat-select formControlName="cenarioSimulacao">
              @for (c of cenarios; track c.valor) {
                <mat-option [value]="c.valor">{{ c.rotulo }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        </div>
      </form>
      @for (e of erros(); track e) {
        <div class="erro-texto pequeno">{{ e }}</div>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-avulsa" [disabled]="salvando()">Adicionar</button>
    </mat-dialog-actions>
  `,
  styles: `
    .escolha {
      display: flex;
      gap: 8px;
      align-items: flex-start;
      mat-form-field {
        flex: 1;
      }
      button {
        margin-top: 8px;
      }
    }
  `,
})
export class AvulsaDialog implements OnInit {
  protected readonly data = inject<{ competenciaId: number; rotulo: string; ano: number; mes: number }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<AvulsaDialog>);
  private readonly api = inject(Api);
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
  protected readonly servicoEscolhido = computed(() => this.servicos().find((s) => s.id === this.servicoId()));

  constructor() {
    this.form.controls.servicoCatalogoId.valueChanges.subscribe((v) => this.servicoId.set(v));
  }

  ngOnInit(): void {
    this.api.clientes(false).subscribe((l) => this.clientes.set(l));
    this.api.servicos(false).subscribe((l) => this.servicos.set(l));
  }

  protected novoCliente(): void {
    this.dialog
      .open(ClienteDialog, { data: { id: null }, width: '760px', maxWidth: '100vw', autoFocus: false })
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
      .open(ServicoDialog, { data: { id: null }, width: '860px', maxWidth: '100vw', autoFocus: false })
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
