import { Component, effect, input, signal } from '@angular/core';
import { AbstractControl, FormBuilder, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { DadosServico, DadosTomador, Endereco, Municipio } from '../core/modelos';
import { OPCOES_TRIBUTACAO } from '../core/rotulos';
import { MesAno } from '../core/variaveis';
import { ErroCampo, MunicipioIbge } from './campo';
import { Mascara, validarDocumento } from './mascara';
import { TextoVariavel } from './texto-variavel';

export function formEndereco(fb: FormBuilder, e?: Endereco | null): FormGroup {
  return fb.group({
    cep: [e?.cep ?? '', Validators.pattern(/^\d{8}$/)],
    logradouro: [e?.logradouro ?? ''],
    numero: [e?.numero ?? ''],
    complemento: [e?.complemento ?? ''],
    bairro: [e?.bairro ?? ''],
    codigoMunicipio: [e?.codigoMunicipio ?? '', Validators.pattern(/^\d{7}$/)],
    nomeMunicipio: [e?.nomeMunicipio ?? ''],
    uf: [e?.uf ?? '', Validators.pattern(/^[A-Z]{2}$/)],
  });
}

export function formTomador(fb: FormBuilder, t?: DadosTomador | null): FormGroup {
  return fb.group({
    documento: [t?.documento ?? '', [Validators.required, validarDocumento]],
    nome: [t?.nome ?? '', Validators.required],
    email: [t?.email ?? '', Validators.email],
    telefone: [t?.telefone ?? '', Validators.minLength(10)],
    inscricaoMunicipal: [t?.inscricaoMunicipal ?? ''],
    endereco: formEndereco(fb, t?.endereco),
  });
}

/** Tributação do ISSQN escolhida (o valor inicial "Não informado" não pode ser enviado na DPS). */
function tributacaoEscolhida(c: AbstractControl): ValidationErrors | null {
  return !c.value || c.value === 'NaoInformado' ? { required: true } : null;
}

const CAMPOS_IBS_CBS = ['cstIbsCbs', 'classificacaoTributariaIbsCbs', 'indicadorOperacaoIbsCbs'] as const;

/** IBS/CBS é tudo ou nada: com qualquer campo preenchido, exige CST, cClassTrib e o código NBS (E0322). */
function ibsCbsCompleto(g: AbstractControl): ValidationErrors | null {
  const v = (k: string) => !!g.get(k)?.value;
  if (!CAMPOS_IBS_CBS.some(v)) return null;
  return v('cstIbsCbs') && v('classificacaoTributariaIbsCbs') && v('codigoNbs') ? null : { ibsCbs: true };
}

export function formServico(fb: FormBuilder, s?: DadosServico | null, municipioPadrao?: string | null): FormGroup {
  return fb.group(
    {
      descricao: [s?.descricao ?? '', [Validators.required, Validators.maxLength(2000)]],
      codigoTributacaoNacional: [s?.codigoTributacaoNacional ?? '', [Validators.required, Validators.pattern(/^\d{6}$/)]],
      codigoTributacaoMunicipal: [s?.codigoTributacaoMunicipal ?? '', Validators.pattern(/^\d{3}$/)],
      codigoNbs: [s?.codigoNbs ?? '', Validators.pattern(/^\d{9}$/)],
      codigoMunicipioPrestacao: [s?.codigoMunicipioPrestacao ?? municipioPadrao ?? '', [Validators.required, Validators.pattern(/^\d{7}$/)]],
      tributacaoIssqn: [s?.tributacaoIssqn ?? 'NaoInformado', tributacaoEscolhida],
      aliquotaIss: [s?.aliquotaIss ?? null, [Validators.min(0), Validators.max(5)]],
      issRetido: [s?.issRetido ?? false],
      cstIbsCbs: [s?.cstIbsCbs ?? '', Validators.pattern(/^\d{3}$/)],
      classificacaoTributariaIbsCbs: [s?.classificacaoTributariaIbsCbs ?? '', Validators.pattern(/^\d{6}$/)],
      indicadorOperacaoIbsCbs: [s?.indicadorOperacaoIbsCbs ?? '', Validators.pattern(/^\d{6}$/)],
      informacoesComplementares: [s?.informacoesComplementares ?? ''],
    },
    { validators: ibsCbsCompleto },
  );
}

/**
 * Antes de salvar: se há erro, destaca os campos, foca o primeiro e devolve false.
 * O backend valida de novo; isto só evita a ida e volta e mostra onde está o problema.
 */
export function conferirFormulario(form: FormGroup, raiz: HTMLElement | null): boolean {
  if (form.valid) return true;
  // Desmarca antes para que todo campo mude de estado e as mensagens apareçam mesmo nos já tocados.
  form.markAsUntouched();
  form.markAllAsTouched();
  setTimeout(() => {
    const campo = raiz?.querySelector<HTMLElement>('input.ng-invalid, select.ng-invalid, textarea.ng-invalid');
    const alvo = campo ?? raiz?.querySelector<HTMLElement>('.erro-campo');
    alvo?.scrollIntoView({ block: 'center', behavior: 'smooth' });
    campo?.focus({ preventScroll: true });
  });
  return false;
}

/** Campos de endereço (emissor e tomador). */
@Component({
  selector: 'app-campos-endereco',
  imports: [ReactiveFormsModule, Mascara, ErroCampo, MunicipioIbge],
  template: `
    <div class="grade" [formGroup]="grupo()">
      <div class="campo c-3">
        <label [for]="p + 'cep'">CEP</label>
        <input [id]="p + 'cep'" formControlName="cep" mascara="cep" placeholder="00000-000" autocomplete="postal-code" />
        <app-erro-campo [controle]="grupo().get('cep')" mensagem="O CEP tem 8 dígitos." />
      </div>
      <div class="campo c-6">
        <label [for]="p + 'logradouro'">Logradouro</label>
        <input [id]="p + 'logradouro'" formControlName="logradouro" />
      </div>
      <div class="campo c-3">
        <label [for]="p + 'numero'">Número</label>
        <input [id]="p + 'numero'" formControlName="numero" />
      </div>
      <div class="campo c-6">
        <label [for]="p + 'complemento'">Complemento</label>
        <input [id]="p + 'complemento'" formControlName="complemento" />
      </div>
      <div class="campo c-6">
        <label [for]="p + 'bairro'">Bairro</label>
        <input [id]="p + 'bairro'" formControlName="bairro" />
      </div>
      <div class="campo c-4">
        <label [for]="p + 'ibge'">Código IBGE do município</label>
        <input [id]="p + 'ibge'" formControlName="codigoMunicipio" mascara="digitos" maxlength="7" placeholder="7 dígitos" />
        <app-municipio-ibge [controle]="grupo().get('codigoMunicipio')" (encontrado)="preencherMunicipio($event)" />
        <app-erro-campo [controle]="grupo().get('codigoMunicipio')" mensagem="O código IBGE tem 7 dígitos." />
      </div>
      <div class="campo c-6">
        <label [for]="p + 'municipio'">Município</label>
        <input [id]="p + 'municipio'" formControlName="nomeMunicipio" />
      </div>
      <div class="campo c-2">
        <label [for]="p + 'uf'">UF</label>
        <input [id]="p + 'uf'" formControlName="uf" mascara="uf" />
      </div>
    </div>
  `,
})
export class CamposEndereco {
  readonly grupo = input.required<FormGroup>();
  /** Prefixo dos ids, para não repetir ids quando há mais de um endereço na tela. */
  readonly prefixo = input('end');
  protected get p(): string {
    return this.prefixo() + '-';
  }

  /** Completa município e UF a partir do código IBGE, sem sobrescrever o que já foi digitado. */
  protected preencherMunicipio(m: Municipio): void {
    const nome = this.grupo().get('nomeMunicipio');
    const uf = this.grupo().get('uf');
    if (nome && !nome.value && m.nome) nome.setValue(m.nome);
    if (uf && !uf.value && m.uf) uf.setValue(m.uf);
  }
}

@Component({
  selector: 'app-campos-tomador',
  imports: [ReactiveFormsModule, MatIconModule, CamposEndereco, Mascara, ErroCampo],
  template: `
    <div class="grade" [formGroup]="grupo()">
      <div class="campo c-4">
        <label for="tom-documento">CPF ou CNPJ</label>
        <input id="tom-documento" formControlName="documento" mascara="documento" class="nums" />
        <app-erro-campo [controle]="grupo().get('documento')" mensagem="Informe um CPF ou CNPJ válido." />
      </div>
      <div class="campo c-8">
        <label for="tom-nome">Nome ou razão social</label>
        <input id="tom-nome" formControlName="nome" autocomplete="off" />
        <app-erro-campo [controle]="grupo().get('nome')" mensagem="Informe o nome ou a razão social." />
      </div>
      <div class="campo c-5">
        <label for="tom-email">E-mail <span class="opcional">opcional</span></label>
        <input id="tom-email" formControlName="email" type="email" autocomplete="off" />
        <app-erro-campo [controle]="grupo().get('email')" mensagem="E-mail inválido." />
      </div>
      <div class="campo c-3">
        <label for="tom-telefone">Telefone <span class="opcional">opcional</span></label>
        <input id="tom-telefone" formControlName="telefone" mascara="telefone" placeholder="(00) 00000-0000" class="nums" />
        <app-erro-campo [controle]="grupo().get('telefone')" mensagem="Informe o DDD e o número." />
      </div>
      <div class="campo c-4">
        <label for="tom-im">Inscrição municipal <span class="opcional">opcional</span></label>
        <input id="tom-im" formControlName="inscricaoMunicipal" autocomplete="off" />
      </div>
    </div>
    <details class="expansivel" [open]="temEndereco()">
      <summary>
        <mat-icon class="seta">chevron_right</mat-icon>
        <span>Endereço</span>
        <span class="opcional">opcional</span>
      </summary>
      <div class="dentro">
        <app-campos-endereco [grupo]="$any(grupo().get('endereco'))" prefixo="tom-end" />
      </div>
    </details>
  `,
  styles: `
    .expansivel {
      margin-top: 16px;
    }
  `,
})
export class CamposTomador {
  readonly grupo = input.required<FormGroup>();
  protected temEndereco(): boolean {
    const e = this.grupo().get('endereco')?.value as Endereco | undefined;
    return !!e && Object.values(e).some((v) => !!v);
  }
}

@Component({
  selector: 'app-campos-servico',
  imports: [ReactiveFormsModule, MatCheckboxModule, MatIconModule, TextoVariavel, Mascara, ErroCampo, MunicipioIbge],
  template: `
    <div class="grade" [formGroup]="grupo()">
      <app-texto-variavel
        class="c-12"
        [controle]="grupo().get('descricao')"
        rotulo="Descrição do serviço"
        [linhas]="3"
        [emissao]="emissao()"
        [referencia]="referencia()"
        [mostrarDica]="mostrarDicaVariaveis()"
      />
      <app-erro-campo class="c-12 sem-gap" [controle]="grupo().get('descricao')" mensagem="Informe a descrição do serviço." />

      <div class="campo c-4">
        <label for="srv-ctn">Código de tributação nacional</label>
        <input id="srv-ctn" formControlName="codigoTributacaoNacional" mascara="tributacao-nacional" placeholder="00.00.00" class="nums" />
        <small>Item da lista nacional de serviços.</small>
        <app-erro-campo [controle]="grupo().get('codigoTributacaoNacional')" mensagem="Informe os 6 dígitos do código." />
      </div>
      <div class="campo c-4">
        <label for="srv-municipio">Município da prestação</label>
        <input id="srv-municipio" formControlName="codigoMunicipioPrestacao" mascara="digitos" maxlength="7" placeholder="Código IBGE, 7 dígitos" class="nums" />
        <app-municipio-ibge [controle]="grupo().get('codigoMunicipioPrestacao')" />
        <app-erro-campo [controle]="grupo().get('codigoMunicipioPrestacao')" mensagem="Informe o código IBGE com 7 dígitos." />
      </div>
      <div class="campo c-4">
        <label for="srv-trib">Tributação do ISSQN</label>
        <select id="srv-trib" formControlName="tributacaoIssqn">
          <option [ngValue]="'NaoInformado'" disabled>Selecione</option>
          @for (o of tributacao; track o.valor) {
            <option [ngValue]="o.valor">{{ o.rotulo }}</option>
          }
        </select>
        <app-erro-campo [controle]="grupo().get('tributacaoIssqn')" mensagem="Escolha a tributação do ISSQN." />
      </div>

      <div class="campo c-4">
        <label for="srv-nbs">Código NBS <span class="opcional">opcional</span></label>
        <input id="srv-nbs" formControlName="codigoNbs" mascara="nbs" placeholder="0.0000.00.00" class="nums" />
        <small>Obrigatório só com IBS/CBS.</small>
        <app-erro-campo [controle]="grupo().get('codigoNbs')" mensagem="O código NBS tem 9 dígitos." />
      </div>
      <div class="campo c-4">
        <label for="srv-ctm">Código municipal <span class="opcional">opcional</span></label>
        <input id="srv-ctm" formControlName="codigoTributacaoMunicipal" mascara="digitos" maxlength="3" placeholder="3 dígitos" class="nums" />
        <small>Só se o município usar um código próprio.</small>
        <app-erro-campo [controle]="grupo().get('codigoTributacaoMunicipal')" mensagem="O código municipal tem 3 dígitos." />
      </div>
      <div class="campo c-4">
        <label for="srv-aliquota">Alíquota do ISS (%) <span class="opcional">opcional</span></label>
        <input id="srv-aliquota" formControlName="aliquotaIss" type="number" step="0.01" min="0" max="5" />
        <small>Usada só quando o cliente retém o ISS.</small>
        <app-erro-campo [controle]="grupo().get('aliquotaIss')" mensagem="A alíquota vai de 0 a 5%." />
      </div>
      @if (mostrarIssRetido()) {
        <div class="c-12">
          <mat-checkbox formControlName="issRetido">ISS retido pelo tomador</mat-checkbox>
        </div>
      }

      <details class="expansivel c-12" [open]="ibsAberto()" (toggle)="ibsAberto.set($any($event.target).open)">
        <summary>
          <mat-icon class="seta">chevron_right</mat-icon>
          <span>IBS e CBS (Reforma Tributária)</span>
          <span class="opcional">opcional</span>
        </summary>
        <div class="dentro">
          <p class="explicacao">
            Empresas do Simples Nacional podem deixar em branco: para o Simples, o envio só passa a ser obrigatório em
            2027. Se preencher, informe o CST, a classificação e o código NBS acima. Os valores dos tributos são
            calculados pelo sistema nacional.
          </p>
          <div class="grade">
            <div class="campo c-4">
              <label for="srv-cst">CST</label>
              <input id="srv-cst" formControlName="cstIbsCbs" mascara="digitos" maxlength="3" placeholder="3 dígitos" class="nums" />
              <app-erro-campo [controle]="grupo().get('cstIbsCbs')" mensagem="O CST tem 3 dígitos." />
            </div>
            <div class="campo c-4">
              <label for="srv-cclass">Classificação (cClassTrib)</label>
              <input id="srv-cclass" formControlName="classificacaoTributariaIbsCbs" mascara="digitos" maxlength="6" placeholder="6 dígitos" class="nums" />
              <app-erro-campo [controle]="grupo().get('classificacaoTributariaIbsCbs')" mensagem="A classificação tem 6 dígitos." />
            </div>
            <div class="campo c-4">
              <label for="srv-ind">Indicador da operação <span class="opcional">opcional</span></label>
              <input id="srv-ind" formControlName="indicadorOperacaoIbsCbs" mascara="digitos" maxlength="6" placeholder="6 dígitos" class="nums" />
              <app-erro-campo [controle]="grupo().get('indicadorOperacaoIbsCbs')" mensagem="O indicador tem 6 dígitos." />
            </div>
          </div>
          <app-erro-campo
            [controle]="grupo()"
            erro="ibsCbs"
            mensagem="Para enviar IBS/CBS, preencha o CST, a classificação e o código NBS, ou deixe tudo em branco."
          />
        </div>
      </details>

      <app-texto-variavel
        class="c-12"
        [controle]="grupo().get('informacoesComplementares')"
        rotulo="Informações complementares"
        [opcional]="true"
        [linhas]="2"
        [emissao]="emissao()"
        [referencia]="referencia()"
        [mostrarDica]="false"
      />
    </div>
  `,
  styles: `
    .sem-gap {
      margin-top: -10px;
    }
    .explicacao {
      margin: 0 0 14px;
      font-size: 12px;
      line-height: 1.5;
      color: var(--texto-2);
    }
  `,
})
export class CamposServico {
  readonly grupo = input.required<FormGroup>();
  /** No cadastro de serviço a retenção não se aplica: ela é definida no cliente. */
  readonly mostrarIssRetido = input(true);
  readonly mostrarDicaVariaveis = input(true);
  /** Meses usados na prévia das variáveis (padrão: mês atual e o anterior). */
  readonly emissao = input<MesAno | null>(null);
  readonly referencia = input<MesAno | null>(null);
  protected readonly tributacao = OPCOES_TRIBUTACAO.filter((o) => o.valor !== 'NaoInformado');
  protected readonly ibsAberto = signal(false);

  constructor() {
    // A seção do IBS/CBS começa aberta quando já tem dados e abre sozinha se tiver erro ao salvar.
    effect((aoLimpar) => {
      const g = this.grupo();
      this.ibsAberto.set(CAMPOS_IBS_CBS.some((k) => !!g.get(k)?.value));
      const s = g.events.subscribe(() => {
        const comErro = g.hasError('ibsCbs') || CAMPOS_IBS_CBS.some((k) => g.get(k)?.invalid);
        if (comErro && g.touched) this.ibsAberto.set(true);
      });
      aoLimpar(() => s.unsubscribe());
    });
  }
}

/** Converte o valor do formulário para o DTO, transformando textos vazios em null. */
export function limpar<T>(v: T): T {
  if (v === '' || v === undefined) return null as T;
  if (Array.isArray(v)) return v.map(limpar) as T;
  if (v && typeof v === 'object') {
    return Object.fromEntries(Object.entries(v).map(([k, x]) => [k, limpar(x)])) as T;
  }
  return v;
}
