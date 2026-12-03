import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Api } from '../../core/api';
import { documento } from '../../core/formato';
import { ClienteResumo, ServicoResumo } from '../../core/modelos';
import { ClienteDialog } from './cliente-dialog';
import { ServicoDialog } from './servico-dialog';

const ESTILOS = `
  .filtros { display: flex; gap: 12px; align-items: center; flex-wrap: wrap; margin-bottom: 8px; }
  .filtros .busca { width: 320px; max-width: 100%; }
  .lista { padding: 0; }
  .item { display: flex; align-items: center; gap: 12px; padding: 10px 14px; border-bottom: 1px solid #eceff3;
          width: 100%; background: none; border-left: 0; border-right: 0; border-top: 0; text-align: left; font: inherit;
          cursor: pointer; color: inherit; }
  .item:hover { background: #f7f9fc; }
  .item.inativo { opacity: 0.6; }
  .principal { flex: 1; display: grid; gap: 2px; min-width: 0; }
  .principal .descricao { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .tag { border: 1px solid var(--borda); border-radius: 6px; padding: 0 6px; font-size: 11px; white-space: nowrap; }
  .vazio { padding: 16px; }
`;

@Component({
  selector: 'app-clientes',
  imports: [FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule],
  template: `
    <div class="conteudo">
      <div class="titulo-pagina">
        <h1>Clientes</h1>
        <span class="suave">{{ lista().length }} cadastrado(s)</span>
        <span class="espaco"></span>
        <button mat-flat-button (click)="abrir(null)"><mat-icon>person_add</mat-icon> Novo cliente</button>
      </div>
      <div class="filtros">
        <mat-form-field class="busca">
          <mat-icon matPrefix>search</mat-icon>
          <input matInput placeholder="Buscar por nome ou documento" [ngModel]="busca()" (ngModelChange)="busca.set($event)" />
        </mat-form-field>
        <mat-button-toggle-group [value]="inativos()" (change)="inativos.set($event.value); carregar()">
          <mat-button-toggle [value]="false">Ativos</mat-button-toggle>
          <mat-button-toggle [value]="true">Todos</mat-button-toggle>
        </mat-button-toggle-group>
      </div>
      @if (carregando()) {
        <mat-progress-bar mode="indeterminate" />
      }
      <div class="cartao lista">
        @for (c of filtrados(); track c.id) {
          <button class="item" [class.inativo]="!c.ativo" (click)="abrir(c.id)">
            <div class="principal">
              <strong>{{ c.nome }}</strong>
              <span class="suave pequeno">{{ doc(c.documento) }}{{ c.email ? ' · ' + c.email : '' }}</span>
            </div>
            @if (c.issRetido) {
              <span class="tag">retém ISS</span>
            }
            @if (!c.ativo) {
              <span class="tag">inativo</span>
            }
            <span class="suave pequeno">{{ c.recorrencias }} recorrência(s)</span>
            <mat-icon class="suave">chevron_right</mat-icon>
          </button>
        } @empty {
          <p class="suave vazio">Nenhum cliente encontrado.</p>
        }
      </div>
    </div>
  `,
  styles: ESTILOS,
})
export class ClientesPagina implements OnInit {
  private readonly api = inject(Api);
  private readonly dialog = inject(MatDialog);
  protected readonly lista = signal<ClienteResumo[]>([]);
  protected readonly carregando = signal(true);
  protected readonly busca = signal('');
  protected readonly inativos = signal(false);
  protected readonly doc = documento;
  protected readonly filtrados = computed(() => {
    const b = this.busca().trim().toLowerCase();
    const digitos = b.replace(/\D/g, '');
    return this.lista().filter((c) => !b || c.nome.toLowerCase().includes(b) || (!!digitos && c.documento.includes(digitos)));
  });

  ngOnInit(): void {
    this.carregar();
  }

  protected carregar(): void {
    this.carregando.set(true);
    this.api.clientes(this.inativos()).subscribe({
      next: (l) => {
        this.lista.set(l);
        this.carregando.set(false);
      },
      error: () => this.carregando.set(false),
    });
  }

  protected abrir(id: number | null): void {
    this.dialog
      .open(ClienteDialog, { data: { id }, width: '760px', maxWidth: '100vw', autoFocus: false })
      .afterClosed()
      .subscribe(() => this.carregar());
  }
}

@Component({
  selector: 'app-servicos',
  imports: [FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule],
  template: `
    <div class="conteudo">
      <div class="titulo-pagina">
        <h1>Serviços</h1>
        <span class="suave">{{ lista().length }} cadastrado(s)</span>
        <span class="espaco"></span>
        <button mat-flat-button (click)="abrir(null)"><mat-icon>add</mat-icon> Novo serviço</button>
      </div>
      <div class="filtros">
        <mat-button-toggle-group [value]="inativos()" (change)="inativos.set($event.value); carregar()">
          <mat-button-toggle [value]="false">Ativos</mat-button-toggle>
          <mat-button-toggle [value]="true">Todos</mat-button-toggle>
        </mat-button-toggle-group>
      </div>
      @if (carregando()) {
        <mat-progress-bar mode="indeterminate" />
      }
      <div class="cartao lista">
        @for (s of lista(); track s.id) {
          <button class="item" [class.inativo]="!s.ativo" (click)="abrir(s.id)">
            <div class="principal">
              <strong>{{ s.nome }}</strong>
              <span class="pequeno descricao">{{ s.descricao }}</span>
              <span class="suave pequeno">
                cTribNac {{ s.codigoTributacaoNacional || '—' }} · NBS {{ s.codigoNbs || '—' }}
              </span>
            </div>
            @if (!s.ativo) {
              <span class="tag">inativo</span>
            }
            <span class="suave pequeno">{{ s.recorrencias }} recorrência(s)</span>
            <mat-icon class="suave">chevron_right</mat-icon>
          </button>
        } @empty {
          <p class="suave vazio">Nenhum serviço cadastrado.</p>
        }
      </div>
    </div>
  `,
  styles: ESTILOS,
})
export class ServicosPagina implements OnInit {
  private readonly api = inject(Api);
  private readonly dialog = inject(MatDialog);
  protected readonly lista = signal<ServicoResumo[]>([]);
  protected readonly carregando = signal(true);
  protected readonly inativos = signal(false);

  ngOnInit(): void {
    this.carregar();
  }

  protected carregar(): void {
    this.carregando.set(true);
    this.api.servicos(this.inativos()).subscribe({
      next: (l) => {
        this.lista.set(l);
        this.carregando.set(false);
      },
      error: () => this.carregando.set(false),
    });
  }

  protected abrir(id: number | null): void {
    this.dialog
      .open(ServicoDialog, { data: { id }, width: '860px', maxWidth: '100vw', autoFocus: false })
      .afterClosed()
      .subscribe(() => this.carregar());
  }
}
