import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Api } from '../../core/api';
import { documento } from '../../core/formato';
import { ClienteResumo, ServicoResumo } from '../../core/modelos';
import { ClienteDialog } from './cliente-dialog';
import { ServicoDialog } from './servico-dialog';

const ESTILOS = `
  .tabela td.descricao { max-width: 420px; }
  .tabela td.descricao span { display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  tr.inativo td:not(.fim) { opacity: 0.55; }
  .nome { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
  .carregando { margin: -1px 0 0; }
`;

@Component({
  selector: 'app-clientes',
  imports: [FormsModule, MatButtonModule, MatIconModule, MatProgressBarModule],
  template: `
    <div class="pagina">
      <header class="cabecalho-pagina">
        <div class="titulos">
          <h1>Clientes</h1>
          <p class="subtitulo">Tomadores dos serviços. Cadastre uma vez e use nas recorrências e notas avulsas.</p>
        </div>
        <div class="acoes">
          <button mat-flat-button (click)="abrir(null)"><mat-icon>add</mat-icon> Novo cliente</button>
        </div>
      </header>

      <div class="barra-filtros">
        <label class="com-prefixo busca">
          <mat-icon class="prefixo">search</mat-icon>
          <input class="ctl" placeholder="Buscar por nome ou documento" aria-label="Buscar clientes" [ngModel]="busca()" (ngModelChange)="busca.set($event)" />
        </label>
        <div class="segmentos" role="group" aria-label="Situação do cadastro">
          <button [class.ativo]="!inativos()" (click)="mostrarInativos(false)">Ativos</button>
          <button [class.ativo]="inativos()" (click)="mostrarInativos(true)">Todos</button>
        </div>
        <span class="espaco"></span>
        <span class="suave">{{ filtrados().length }} {{ filtrados().length === 1 ? 'cliente' : 'clientes' }}</span>
      </div>

      <div class="cartao">
        @if (carregando()) {
          <mat-progress-bar class="carregando" mode="indeterminate" />
        }
        @if (filtrados().length) {
          <div class="tabela-wrap">
            <table class="tabela">
              <thead>
                <tr>
                  <th>Nome</th>
                  <th>Documento</th>
                  <th>E-mail</th>
                  <th class="num">Recorrências</th>
                  <th class="fim"><span class="cdk-visually-hidden">Abrir</span></th>
                </tr>
              </thead>
              <tbody>
                @for (c of filtrados(); track c.id) {
                  <tr class="clicavel" [class.inativo]="!c.ativo">
                    <td>
                      <div class="nome">
                        <button class="link-linha" (click)="abrir(c.id)">{{ c.nome }}</button>
                        @if (c.issRetido) {
                          <span class="etiqueta">Retém ISS</span>
                        }
                        @if (!c.ativo) {
                          <span class="etiqueta">Inativo</span>
                        }
                      </div>
                    </td>
                    <td class="secundario nums">{{ doc(c.documento) }}</td>
                    <td class="secundario">{{ c.email || '—' }}</td>
                    <td class="num">{{ c.recorrencias }}</td>
                    <td class="fim"><mat-icon class="i-20">chevron_right</mat-icon></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else if (!carregando()) {
          <div class="estado-vazio">
            <span class="icone"><mat-icon>group</mat-icon></span>
            @if (busca()) {
              <h3>Nenhum cliente encontrado</h3>
              <p>Confira o nome ou o documento digitado.</p>
            } @else {
              <h3>Nenhum cliente cadastrado</h3>
              <p>Cadastre os tomadores uma vez e escolha-os nas recorrências.</p>
              <button mat-flat-button (click)="abrir(null)"><mat-icon>add</mat-icon> Novo cliente</button>
            }
          </div>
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

  protected mostrarInativos(v: boolean): void {
    this.inativos.set(v);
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
      .open(ClienteDialog, { data: { id }, width: '760px', autoFocus: false })
      .afterClosed()
      .subscribe(() => this.carregar());
  }
}

@Component({
  selector: 'app-servicos',
  imports: [MatButtonModule, MatIconModule, MatProgressBarModule],
  template: `
    <div class="pagina">
      <header class="cabecalho-pagina">
        <div class="titulos">
          <h1>Serviços</h1>
          <p class="subtitulo">Texto padrão da nota e códigos fiscais de cada serviço prestado.</p>
        </div>
        <div class="acoes">
          <button mat-flat-button (click)="abrir(null)"><mat-icon>add</mat-icon> Novo serviço</button>
        </div>
      </header>

      <div class="barra-filtros">
        <div class="segmentos" role="group" aria-label="Situação do cadastro">
          <button [class.ativo]="!inativos()" (click)="mostrarInativos(false)">Ativos</button>
          <button [class.ativo]="inativos()" (click)="mostrarInativos(true)">Todos</button>
        </div>
        <span class="espaco"></span>
        <span class="suave">{{ lista().length }} {{ lista().length === 1 ? 'serviço' : 'serviços' }}</span>
      </div>

      <div class="cartao">
        @if (carregando()) {
          <mat-progress-bar class="carregando" mode="indeterminate" />
        }
        @if (lista().length) {
          <div class="tabela-wrap">
            <table class="tabela">
              <thead>
                <tr>
                  <th>Serviço</th>
                  <th>Descrição na nota</th>
                  <th>Cód. nacional</th>
                  <th>NBS</th>
                  <th class="num">Recorrências</th>
                  <th class="fim"><span class="cdk-visually-hidden">Abrir</span></th>
                </tr>
              </thead>
              <tbody>
                @for (s of lista(); track s.id) {
                  <tr class="clicavel" [class.inativo]="!s.ativo">
                    <td>
                      <div class="nome">
                        <button class="link-linha" (click)="abrir(s.id)">{{ s.nome }}</button>
                        @if (!s.ativo) {
                          <span class="etiqueta">Inativo</span>
                        }
                      </div>
                    </td>
                    <td class="descricao secundario"><span [title]="s.descricao">{{ s.descricao }}</span></td>
                    <td class="secundario nums">{{ s.codigoTributacaoNacional || '—' }}</td>
                    <td class="secundario nums">{{ s.codigoNbs || '—' }}</td>
                    <td class="num">{{ s.recorrencias }}</td>
                    <td class="fim"><mat-icon class="i-20">chevron_right</mat-icon></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else if (!carregando()) {
          <div class="estado-vazio">
            <span class="icone"><mat-icon>design_services</mat-icon></span>
            <h3>Nenhum serviço cadastrado</h3>
            <p>Cadastre o texto e os códigos fiscais uma vez e reaproveite em todas as recorrências.</p>
            <button mat-flat-button (click)="abrir(null)"><mat-icon>add</mat-icon> Novo serviço</button>
          </div>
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

  protected mostrarInativos(v: boolean): void {
    this.inativos.set(v);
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
      .open(ServicoDialog, { data: { id }, width: '820px', autoFocus: false })
      .afterClosed()
      .subscribe(() => this.carregar());
  }
}
